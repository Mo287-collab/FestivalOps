#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using FestivalOps.Models;
using MySqlConnector;

namespace FestivalOps.Data
{
    /// <summary>
    /// The Data Access layer: the ONLY place in the application that contains SQL.
    ///
    /// Design notes:
    ///   * Every query is parameterised (@name), which prevents SQL injection.
    ///   * Every method opens its own short-lived connection inside a using block;
    ///     the driver's connection pool makes this cheap.
    ///   * Changes that touch several tables run inside one transaction, so they
    ///     either all succeed or all roll back (ACID).
    ///   * The database is the single source of truth: nothing is cached in memory.
    /// </summary>
    public class MySqlPersonRepository : IPersonRepository
    {
        // ---------------------------------------------------------------------
        // WHY THE QUERIES LOOK THE WAY THEY DO (useful to explain in the video)
        //
        //  * Class-table inheritance: "person" is the parent table; performer, crew and vendor
        //    are child tables that share its primary key. Reading a person therefore LEFT JOINs
        //    the three children: exactly one of them has a row, the other two give NULLs.
        //  * Many-to-many data (genres, categories) lives in link tables. Reading it in separate
        //    small queries avoids duplicated rows and the length limit of GROUP_CONCAT.
        //  * Writing a person touches several tables, so Add and Update run inside a transaction:
        //    either every table is changed or none is.
        //  * Errors: each public method catches MySqlException and re-throws a DataAccessException,
        //    so the layers above never see the database driver's own types.
        // ---------------------------------------------------------------------
        // One SELECT builds the whole object graph: the parent row plus whichever
        // child table matches the role (class-table inheritance, LEFT JOINs).
        // Aliases used in all three SELECTs: p = person, pf = performer, c = crew, v = vendor.
        // Every WHERE clause appended later refers to these aliases (for example p.person_id).
        private const string PersonSelect = @"
            SELECT p.person_id, p.name, p.telephone, p.email, p.role,
                   pf.fee,
                   c.hourly_rate, c.employment_type, c.weekly_hours,
                   v.stall_name
            FROM person p
            LEFT JOIN performer pf ON pf.person_id = p.person_id
            LEFT JOIN crew c       ON c.person_id  = p.person_id
            LEFT JOIN vendor v     ON v.person_id  = p.person_id";

        // The many-to-many data is read with two more queries (instead of
        // GROUP_CONCAT) so there is no length limit and no separator character to clash with.
        private const string GenreSelect = @"
            SELECT pg.person_id, g.name
            FROM performer_genre pg
            JOIN genre g  ON g.genre_id  = pg.genre_id
            JOIN person p ON p.person_id = pg.person_id";

        private const string CategorySelect = @"
            SELECT vc.person_id, pc.name
            FROM vendor_category vc
            JOIN product_category pc ON pc.category_id = vc.category_id
            JOIN person p            ON p.person_id    = vc.person_id";

        // The only state of the repository. There is deliberately NO in-memory list of people:
        // the database is the single source of truth, so nothing can become out of date.
        private readonly string _connectionString;

        public MySqlPersonRepository(string connectionString)
        {
            // Fail immediately if no connection string was supplied, instead of failing later with a
            // confusing driver message.
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentException("A connection string is required.", nameof(connectionString));
            }
            _connectionString = connectionString;
        }

        // ------------------------------------------------------------------
        // Connection check
        // ------------------------------------------------------------------

        /// <inheritdoc />
        public void VerifyConnection()
        {
            // Opening a connection and disposing it straight away is the cheapest way to prove that
            // the server, user name, password and database name are all correct.
            try
            {
                using MySqlConnection connection = OpenConnection();
            }
            catch (MySqlException ex)
            {
                throw Wrap(ex);
            }
        }

        // ------------------------------------------------------------------
        // Create
        // ------------------------------------------------------------------

        /// <inheritdoc />
        public int Add(Person person)
        {
            // Add = one transaction, two steps: the parent row first (to get the generated ID), then
            // the child rows that need that ID as their foreign key.
            if (person == null)
            {
                throw new ArgumentNullException(nameof(person));
            }

            try
            {
                using MySqlConnection connection = OpenConnection();

                // If anything below throws, leaving this block disposes the
                // transaction without a Commit, and the driver rolls it back.
                using MySqlTransaction transaction = connection.BeginTransaction();

                // Step 1: insert the parent row (the database generates the ID).
                int newId;
                using (MySqlCommand command = new MySqlCommand(
                    "INSERT INTO person (name, telephone, email, role) " +
                    "VALUES (@name, @telephone, @email, @role)", connection, transaction))
                {
                    command.Parameters.AddWithValue("@name", person.Name);
                    command.Parameters.AddWithValue("@telephone", person.Telephone);
                    command.Parameters.AddWithValue("@email", person.Email);
                    command.Parameters.AddWithValue("@role", person.Role.ToString());
                    command.ExecuteNonQuery();
                    // LastInsertedId is the AUTO_INCREMENT value MySQL generated for this row. It is read on
                    // the same connection, so two users adding at the same time can never receive each
                    // other's IDs.
                    newId = Convert.ToInt32(command.LastInsertedId);
                }

                // Step 2: insert the role-specific child rows with the new ID.
                // The child INSERT runs on the same connection and transaction, so if it fails (for
                // example a CHECK constraint) the parent row from step 1 is rolled back too.
                InsertChildRows(connection, transaction, newId, person);

                transaction.Commit();

                // Only after a successful commit does the object learn its ID.
                person.AssignId(newId);
                return newId;
            }
            catch (MySqlException ex)
            {
                throw Wrap(ex);
            }
        }

        // ------------------------------------------------------------------
        // Read
        // ------------------------------------------------------------------

        /// <inheritdoc />
        public Person? GetById(int personId)
        {
            // Reuse the shared Load method with a WHERE on the primary key. At most one row can match,
            // so FirstOrDefault returns that person, or null when the ID does not exist.
            List<Person> found = Load(
                " WHERE p.person_id = @id",
                command => command.Parameters.AddWithValue("@id", personId));
            return found.FirstOrDefault();
        }

        /// <inheritdoc />
        public IReadOnlyList<Person> GetAll()
        {
            // An empty WHERE clause and a bind callback that does nothing means "every row".
            return Load("", command => { });
        }

        /// <inheritdoc />
        public IReadOnlyList<Person> GetByRole(PersonRole role)
        {
            // The enum is converted to its name (Performer / Crew / Vendor), which is exactly how the
            // value is stored in the role ENUM column.
            return Load(
                " WHERE p.role = @role",
                command => command.Parameters.AddWithValue("@role", role.ToString()));
        }

        /// <inheritdoc />
        public IReadOnlyList<Person> Search(string term)
        {
            // Extension feature: partial match. The user's text is wrapped in % wildcards, escaped
            // first, and sent as a parameter, so it can never change the meaning of the SQL.
            // Escape the LIKE wildcards so a user typing % or _ searches for those characters.
            string pattern = "%" + EscapeLike(term.Trim()) + "%";
            return Load(
                " WHERE p.name LIKE @pattern OR p.email LIKE @pattern",
                command => command.Parameters.AddWithValue("@pattern", pattern));
        }

        /// <inheritdoc />
        public bool EmailExists(string email, int? excludePersonId = null)
        {
            // COUNT(*) with an exclusion: when editing, the person's own row must not count as a
            // duplicate of themselves.
            try
            {
                using MySqlConnection connection = OpenConnection();
                using MySqlCommand command = new MySqlCommand(
                    "SELECT COUNT(*) FROM person WHERE email = @email AND person_id <> @exclude",
                    connection);
                command.Parameters.AddWithValue("@email", email.Trim());
                // IDs start at 1, so 0 matches no row. That is what "no exclusion" (adding) uses.
                command.Parameters.AddWithValue("@exclude", excludePersonId ?? 0);
                return Convert.ToInt32(command.ExecuteScalar()) > 0;
            }
            catch (MySqlException ex)
            {
                throw Wrap(ex);
            }
        }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------

        /// <inheritdoc />
        public bool Update(Person person)
        {
            // Same pattern as Add: all the writes happen in one transaction, so a failure part-way
            // leaves the database exactly as it was.
            if (person == null)
            {
                throw new ArgumentNullException(nameof(person));
            }

            try
            {
                using MySqlConnection connection = OpenConnection();
                using MySqlTransaction transaction = connection.BeginTransaction();

                // Step 1: update the common fields. The role is never changed.
                int rows;
                using (MySqlCommand command = new MySqlCommand(
                    "UPDATE person SET name = @name, telephone = @telephone, email = @email " +
                    "WHERE person_id = @id", connection, transaction))
                {
                    command.Parameters.AddWithValue("@name", person.Name);
                    command.Parameters.AddWithValue("@telephone", person.Telephone);
                    command.Parameters.AddWithValue("@email", person.Email);
                    command.Parameters.AddWithValue("@id", person.PersonId);
                    rows = command.ExecuteNonQuery();
                }

                if (rows == 0)
                {
                    // No such person: leave without committing, which rolls back.
                    return false;
                }

                // Step 2: update the role-specific rows.
                // The role-specific table is updated on the same transaction as the parent row.
                UpdateChildRows(connection, transaction, person);

                transaction.Commit();
                return true;
            }
            catch (MySqlException ex)
            {
                throw Wrap(ex);
            }
        }

        // ------------------------------------------------------------------
        // Delete
        // ------------------------------------------------------------------

        /// <inheritdoc />
        public bool Delete(int personId)
        {
            // A single DELETE on the parent table is enough: ON DELETE CASCADE in the schema removes
            // the child and link rows. ExecuteNonQuery returns the number of rows deleted
            // (1 = deleted, 0 = no such ID).
            try
            {
                using MySqlConnection connection = OpenConnection();

                // ON DELETE CASCADE in the schema removes the child and link rows automatically.
                using MySqlCommand command = new MySqlCommand(
                    "DELETE FROM person WHERE person_id = @id", connection);
                command.Parameters.AddWithValue("@id", personId);
                return command.ExecuteNonQuery() > 0;
            }
            catch (MySqlException ex)
            {
                throw Wrap(ex);
            }
        }

        // ==================================================================
        // Private helpers
        // ==================================================================

        /// <summary>Opens a new connection (the caller disposes it).</summary>
        private MySqlConnection OpenConnection()
        {
            // If Open() fails the connection object is disposed here, because the caller never
            // receives it and so could not dispose it.
            MySqlConnection connection = new MySqlConnection(_connectionString);
            try
            {
                connection.Open();
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Runs the three SELECTs with the same WHERE clause and assembles the objects.
        /// "whereClause" is always a constant written in this file (never user text);
        /// user values travel only through the bind callback as parameters.
        /// </summary>
        private List<Person> Load(string whereClause, Action<MySqlCommand> bind)
        {
            // Order matters. A connection can have only one open reader at a time, so the two tag
            // queries are read completely (and closed) before the main reader starts.
            try
            {
                using MySqlConnection connection = OpenConnection();

                Dictionary<int, List<string>> genres =
                    ReadTags(connection, GenreSelect + whereClause + " ORDER BY g.name", bind);
                Dictionary<int, List<string>> categories =
                    ReadTags(connection, CategorySelect + whereClause + " ORDER BY pc.name", bind);

                // Now the main query. The same whereClause and parameter are applied, so the genres and
                // categories fetched above belong to exactly the people returned here.
                List<Person> people = new List<Person>();
                using MySqlCommand command = new MySqlCommand(
                    PersonSelect + whereClause + " ORDER BY p.person_id", connection);
                bind(command);
                using MySqlDataReader reader = command.ExecuteReader();
                while (reader.Read())
                {
                    people.Add(MapRow(reader, genres, categories));
                }
                return people;
            }
            catch (MySqlException ex)
            {
                throw Wrap(ex);
            }
        }

        /// <summary>Reads (person_id, name) pairs and groups the names by person.</summary>
        private static Dictionary<int, List<string>> ReadTags(
            MySqlConnection connection, string sql, Action<MySqlCommand> bind)
        {
            // Builds a lookup from person_id to a list of names, for example 7 -> [Jazz, Rock].
            // The rows arrive ordered by name, so each list is already sorted.
            Dictionary<int, List<string>> result = new Dictionary<int, List<string>>();

            using MySqlCommand command = new MySqlCommand(sql, connection);
            bind(command);
            using MySqlDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                int personId = Convert.ToInt32(reader["person_id"]);
                string name = Convert.ToString(reader["name"]) ?? "";

                if (!result.ContainsKey(personId))
                {
                    result[personId] = new List<string>();
                }
                result[personId].Add(name);
            }
            return result;
        }

        /// <summary>
        /// Factory method: the role column decides which subclass to build
        /// (polymorphism at the persistence boundary).
        /// </summary>
        private static Person MapRow(
            MySqlDataReader reader,
            Dictionary<int, List<string>> genres,
            Dictionary<int, List<string>> categories)
        {
            // The role column says which subclass to create, and each case reads only the columns
            // that belong to that role. The constructors validate the data again, so a corrupt
            // database row is reported rather than silently accepted.
            int id = Convert.ToInt32(reader["person_id"]);
            string name = Convert.ToString(reader["name"]) ?? "";
            string telephone = Convert.ToString(reader["telephone"]) ?? "";
            string email = Convert.ToString(reader["email"]) ?? "";
            PersonRole role = Enum.Parse<PersonRole>(Convert.ToString(reader["role"]) ?? "");

            switch (role)
            {
                case PersonRole.Performer:
                {
                    RequireChildRow(reader, "fee", id, role);
                    decimal fee = Convert.ToDecimal(reader["fee"]);
                    return new Performer(id, name, telephone, email, fee, TagsFor(genres, id));
                }
                case PersonRole.Crew:
                {
                    RequireChildRow(reader, "hourly_rate", id, role);
                    decimal rate = Convert.ToDecimal(reader["hourly_rate"]);
                    EmploymentType employment =
                        Enum.Parse<EmploymentType>(Convert.ToString(reader["employment_type"]) ?? "");
                    int hours = Convert.ToInt32(reader["weekly_hours"]);
                    return new Crew(id, name, telephone, email, rate, employment, hours);
                }
                case PersonRole.Vendor:
                {
                    RequireChildRow(reader, "stall_name", id, role);
                    string stall = Convert.ToString(reader["stall_name"]) ?? "";
                    return new Vendor(id, name, telephone, email, stall, TagsFor(categories, id));
                }
                default:
                    throw new DataAccessException($"Person {id} has an unknown role '{role}'.");
            }
        }

        /// <summary>Detects a person row whose role-specific row is missing (inconsistent data).</summary>
        private static void RequireChildRow(MySqlDataReader reader, string column, int id, PersonRole role)
        {
            // A LEFT JOIN returns NULL for the child columns when the child row is missing. Fail
            // loudly with a clear message instead of a confusing cast error later.
            if (reader.IsDBNull(reader.GetOrdinal(column)))
            {
                throw new DataAccessException(
                    $"Data problem: person {id} is a {role} but has no {role} details in the database.");
            }
        }

        private static List<string> TagsFor(Dictionary<int, List<string>> source, int personId)
        {
            // A performer or vendor with no links gets an empty list (the business rules prevent
            // this for new data, but the code does not assume it).
            return source.TryGetValue(personId, out List<string>? tags) ? tags : new List<string>();
        }

        /// <summary>Inserts the performer / crew / vendor row (and link rows) for a new person.</summary>
        private static void InsertChildRows(
            MySqlConnection connection, MySqlTransaction transaction, int personId, Person person)
        {
            // Pattern matching on the object's real type chooses the right INSERT. This is the
            // persistence side of polymorphism: the repository accepts any Person.
            switch (person)
            {
                case Performer performer:
                    using (MySqlCommand command = new MySqlCommand(
                        "INSERT INTO performer (person_id, fee) VALUES (@id, @fee)", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@id", personId);
                        command.Parameters.AddWithValue("@fee", performer.Fee);
                        command.ExecuteNonQuery();
                    }
                    LinkGenres(connection, transaction, personId, performer.Genres);
                    break;

                case Crew crew:
                    using (MySqlCommand command = new MySqlCommand(
                        "INSERT INTO crew (person_id, hourly_rate, employment_type, weekly_hours) " +
                        "VALUES (@id, @rate, @type, @hours)", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@id", personId);
                        command.Parameters.AddWithValue("@rate", crew.HourlyRate);
                        command.Parameters.AddWithValue("@type", crew.Employment.ToString());
                        command.Parameters.AddWithValue("@hours", crew.WeeklyHours);
                        command.ExecuteNonQuery();
                    }
                    break;

                case Vendor vendor:
                    using (MySqlCommand command = new MySqlCommand(
                        "INSERT INTO vendor (person_id, stall_name) VALUES (@id, @stall)", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@id", personId);
                        command.Parameters.AddWithValue("@stall", vendor.StallName);
                        command.ExecuteNonQuery();
                    }
                    LinkCategories(connection, transaction, personId, vendor.Categories);
                    break;

                default:
                    throw new InvalidOperationException("Unsupported person type: " + person.GetType().Name);
            }
        }

        /// <summary>Updates the role-specific rows and rebuilds the genre / category links.</summary>
        private static void UpdateChildRows(
            MySqlConnection connection, MySqlTransaction transaction, Person person)
        {
            // Performers and vendors have a many-to-many list that may have changed. The simplest
            // correct approach is: delete all the old links, then insert the new ones, all inside the
            // caller's transaction.
            switch (person)
            {
                case Performer performer:
                    using (MySqlCommand command = new MySqlCommand(
                        "UPDATE performer SET fee = @fee WHERE person_id = @id", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@fee", performer.Fee);
                        command.Parameters.AddWithValue("@id", performer.PersonId);
                        command.ExecuteNonQuery();
                    }
                    // Simplest correct way to change a many-to-many set: clear it, then re-link.
                    using (MySqlCommand command = new MySqlCommand(
                        "DELETE FROM performer_genre WHERE person_id = @id", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@id", performer.PersonId);
                        command.ExecuteNonQuery();
                    }
                    LinkGenres(connection, transaction, performer.PersonId, performer.Genres);
                    break;

                case Crew crew:
                    using (MySqlCommand command = new MySqlCommand(
                        "UPDATE crew SET hourly_rate = @rate, employment_type = @type, weekly_hours = @hours " +
                        "WHERE person_id = @id", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@rate", crew.HourlyRate);
                        command.Parameters.AddWithValue("@type", crew.Employment.ToString());
                        command.Parameters.AddWithValue("@hours", crew.WeeklyHours);
                        command.Parameters.AddWithValue("@id", crew.PersonId);
                        command.ExecuteNonQuery();
                    }
                    break;

                case Vendor vendor:
                    using (MySqlCommand command = new MySqlCommand(
                        "UPDATE vendor SET stall_name = @stall WHERE person_id = @id", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@stall", vendor.StallName);
                        command.Parameters.AddWithValue("@id", vendor.PersonId);
                        command.ExecuteNonQuery();
                    }
                    using (MySqlCommand command = new MySqlCommand(
                        "DELETE FROM vendor_category WHERE person_id = @id", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@id", vendor.PersonId);
                        command.ExecuteNonQuery();
                    }
                    LinkCategories(connection, transaction, vendor.PersonId, vendor.Categories);
                    break;

                default:
                    throw new InvalidOperationException("Unsupported person type: " + person.GetType().Name);
            }
        }

        /// <summary>
        /// Links a performer to each genre, creating the genre row first when it is new.
        /// INSERT IGNORE skips a genre that already exists (the name is UNIQUE).
        /// </summary>
        private static void LinkGenres(
            MySqlConnection connection, MySqlTransaction transaction, int personId, IEnumerable<string> names)
        {
            // For every genre: 1) create the genre row if it is new, 2) look up its ID, 3) link the
            // performer to it. Reusing existing genre rows keeps the genre table free of duplicates.
            foreach (string genreName in names)
            {
                using (MySqlCommand command = new MySqlCommand(
                    "INSERT IGNORE INTO genre (name) VALUES (@name)", connection, transaction))
                {
                    command.Parameters.AddWithValue("@name", genreName);
                    command.ExecuteNonQuery();
                }

                int genreId;
                using (MySqlCommand command = new MySqlCommand(
                    "SELECT genre_id FROM genre WHERE name = @name", connection, transaction))
                {
                    command.Parameters.AddWithValue("@name", genreName);
                    // The lookup is case-insensitive (the table collation), so "rock" finds the existing "Rock".
                    genreId = Convert.ToInt32(command.ExecuteScalar());
                }

                using (MySqlCommand command = new MySqlCommand(
                    "INSERT IGNORE INTO performer_genre (person_id, genre_id) VALUES (@person, @genre)",
                    connection, transaction))
                {
                    command.Parameters.AddWithValue("@person", personId);
                    command.Parameters.AddWithValue("@genre", genreId);
                    command.ExecuteNonQuery();
                }
            }
        }

        /// <summary>Links a vendor to each product category (same approach as LinkGenres).</summary>
        private static void LinkCategories(
            MySqlConnection connection, MySqlTransaction transaction, int personId, IEnumerable<string> names)
        {
            // Identical idea to LinkGenres, using the product_category and vendor_category tables.
            foreach (string categoryName in names)
            {
                using (MySqlCommand command = new MySqlCommand(
                    "INSERT IGNORE INTO product_category (name) VALUES (@name)", connection, transaction))
                {
                    command.Parameters.AddWithValue("@name", categoryName);
                    command.ExecuteNonQuery();
                }

                int categoryId;
                using (MySqlCommand command = new MySqlCommand(
                    "SELECT category_id FROM product_category WHERE name = @name", connection, transaction))
                {
                    command.Parameters.AddWithValue("@name", categoryName);
                    categoryId = Convert.ToInt32(command.ExecuteScalar());
                }

                using (MySqlCommand command = new MySqlCommand(
                    "INSERT IGNORE INTO vendor_category (person_id, category_id) VALUES (@person, @category)",
                    connection, transaction))
                {
                    command.Parameters.AddWithValue("@person", personId);
                    command.Parameters.AddWithValue("@category", categoryId);
                    command.ExecuteNonQuery();
                }
            }
        }

        /// <summary>Escapes \ % and _ so they are matched literally by LIKE.</summary>
        private static string EscapeLike(string text)
        {
            // The backslash is escaped first; otherwise the backslashes added for % and _ would
            // themselves be doubled.
            return text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        }

        /// <summary>
        /// Converts the driver's exception into a DataAccessException with a message
        /// that tells the user what to do (the raw exception is kept as the inner exception).
        /// </summary>
        private static DataAccessException Wrap(MySqlException ex)
        {
            // Common MySQL error numbers: 1062 duplicate key, 1045 access denied, 1049 unknown
            // database, 1042 / 2002 / 2003 cannot connect. Each becomes a message that tells the user
            // what to do next; the original exception is kept as the inner exception.
            switch (ex.Number)
            {
                case 1062:
                    return new DataAccessException(
                        "That email address is already registered to another person.", ex, true);
                case 1045:
                    return new DataAccessException(
                        "MySQL rejected the user name or password. Check the connection settings in DbConfig.cs.", ex);
                case 1049:
                    return new DataAccessException(
                        "The database 'festival_ops' does not exist. Import databasescheme.sql and then " +
                        "sampledata.sql in phpMyAdmin.", ex);
                case 0:      // some driver versions report connection failures as 0
                case 1042:   // MySqlConnector: unable to connect to any of the specified hosts
                case 2002:   // can't connect through socket
                case 2003:   // can't connect to host
                    return new DataAccessException(
                        "Cannot connect to MySQL. Start the MAMP servers and check that MySQL is on port 8889.", ex);
                default:
                    return new DataAccessException($"Database error ({ex.Number}): {ex.Message}", ex);
            }
        }
    }
}
