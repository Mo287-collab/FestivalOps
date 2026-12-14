#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using FestivalOps.Data;
using FestivalOps.Models;

namespace FestivalOps.Services
{
    /// <summary>
    /// The Business layer. It enforces the rules that need more than one object
    /// (unique e-mail, "at least one genre/category", "does this ID exist?") and
    /// turns every failure into an OperationResult with a friendly message.
    ///
    /// Rules:
    ///   * No SQL here (that is the repository's job).
    ///   * No Console here (that is the view's job).
    ///   * It depends on IPersonRepository, an interface, injected through the constructor.
    /// </summary>
    public class PersonService : IPersonService
    {
        // ---------------------------------------------------------------------
        // Where the rules live (useful to explain in the video):
        //
        //  * FieldRules (Models folder)  single-field rules, written once and shared.
        //  * Person and its subclasses   refuse to hold invalid values (encapsulation).
        //  * PersonService (this class)  rules that involve more than one object or the database:
        //                                unique e-mail, "at least one genre/category", "does this
        //                                ID exist?", and turning every failure into a friendly result.
        //  * The database                CHECK / UNIQUE / FOREIGN KEY constraints as a last safety net.
        // ---------------------------------------------------------------------
        // The service depends on the repository INTERFACE, never on MySQL (Dependency Inversion).
        private readonly IPersonRepository _repository;

        public PersonService(IPersonRepository repository)
        {
            // The repository is injected from Program.cs. Throwing on null catches a wiring mistake
            // immediately instead of at the first use.
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        }

        // ==================================================================
        // Field validators (thin wrappers over the shared FieldRules)
        // ==================================================================

        // The validators below are one-line wrappers over FieldRules. They exist so the controller
        // can ask the BUSINESS layer "is this valid?" without referencing the model rules itself.
        public string? ValidateName(string? name) => FieldRules.NameError(name);

        public string? ValidateTelephone(string? telephone) => FieldRules.TelephoneError(telephone);

        public string? ValidateStallName(string? stallName) => FieldRules.StallNameError(stallName);

        public string? ValidateFee(decimal fee) => FieldRules.FeeError(fee);

        public string? ValidateHourlyRate(decimal hourlyRate) => FieldRules.HourlyRateError(hourlyRate);

        public string? ValidateWeeklyHours(EmploymentType employment, int weeklyHours)
            => FieldRules.WeeklyHoursError(employment, weeklyHours);

        public string? ValidateGenres(IEnumerable<string>? genres)
            => FieldRules.TagListError(genres, "genre", FieldRules.MinGenres);

        public string? ValidateCategories(IEnumerable<string>? categories)
            => FieldRules.TagListError(categories, "product category", FieldRules.MinCategories);

        /// <summary>
        /// Checks the e-mail format and then asks the repository whether another person
        /// already uses it. When editing, the person being edited is excluded so they
        /// can keep their own address.
        /// </summary>
        public string? ValidateEmail(string? email, int? excludePersonId)
        {
            // Two stages: the cheap format check first (no database needed), then the uniqueness
            // check, which asks the repository. A database failure becomes the returned message.
            string? formatError = FieldRules.EmailError(email);
            if (formatError != null)
            {
                return formatError;
            }

            try
            {
                if (_repository.EmailExists(email!.Trim(), excludePersonId))
                {
                    return "That email address is already registered to another person.";
                }
                return null;
            }
            catch (DataAccessException ex)
            {
                return ex.Message;
            }
        }

        // ==================================================================
        // Use cases
        // ==================================================================

        public OperationResult CheckConnection()
        {
            // Called once at start-up so the controller can show a helpful message before the menu.
            try
            {
                _repository.VerifyConnection();
                return OperationResult.Ok("Connected to the database.");
            }
            catch (DataAccessException ex)
            {
                return OperationResult.Fail(ex.Message);
            }
        }

        // ---- Add ----

        /// <inheritdoc />
        public OperationResult<int> AddPerformer(string name, string telephone, string email,
                                                 decimal fee, IEnumerable<string> genres)
        {
            // Add = validate everything, build the entity, save it. FirstError returns the first
            // problem found (or null when every field is valid), checked in the order the fields
            // are asked in.
            string? error = FirstError(
                ValidateName(name), ValidateTelephone(telephone), ValidateEmail(email, null),
                ValidateFee(fee), ValidateGenres(genres));
            if (error != null)
            {
                return OperationResult<int>.Fail(error);
            }

            // The entity is created INSIDE Save's try/catch (hence the lambda), so a rule violation
            // becomes a failed result instead of a crash. The 0 means "no ID yet".
            return Save(() => new Performer(0, name, telephone, email, fee, genres), "Performer");
        }

        /// <inheritdoc />
        public OperationResult<int> AddCrew(string name, string telephone, string email,
                                            decimal hourlyRate, EmploymentType employment, int weeklyHours)
        {
            // Same steps as AddPerformer. ValidateWeeklyHours receives BOTH the type and the hours,
            // because FullTime and PartTime have different allowed ranges.
            string? error = FirstError(
                ValidateName(name), ValidateTelephone(telephone), ValidateEmail(email, null),
                ValidateHourlyRate(hourlyRate), ValidateWeeklyHours(employment, weeklyHours));
            if (error != null)
            {
                return OperationResult<int>.Fail(error);
            }

            return Save(() => new Crew(0, name, telephone, email, hourlyRate, employment, weeklyHours), "Crew member");
        }

        /// <inheritdoc />
        public OperationResult<int> AddVendor(string name, string telephone, string email,
                                              string stallName, IEnumerable<string> categories)
        {
            // Same steps again, with the stall name and the product categories.
            string? error = FirstError(
                ValidateName(name), ValidateTelephone(telephone), ValidateEmail(email, null),
                ValidateStallName(stallName), ValidateCategories(categories));
            if (error != null)
            {
                return OperationResult<int>.Fail(error);
            }

            return Save(() => new Vendor(0, name, telephone, email, stallName, categories), "Vendor");
        }

        // ---- Read ----

        /// <inheritdoc />
        public OperationResult<Person> GetById(int personId)
        {
            // Returns a failed result (not null, not an exception) when the ID does not exist, which is
            // how "ID not found" is handled gracefully by the edit and delete screens.
            try
            {
                Person? person = _repository.GetById(personId);
                if (person == null)
                {
                    return OperationResult<Person>.Fail($"No record found with ID {personId}.");
                }
                return OperationResult<Person>.Ok(person);
            }
            catch (DataAccessException ex)
            {
                return OperationResult<Person>.Fail(ex.Message);
            }
        }

        public OperationResult<IReadOnlyList<Person>> GetAll()
        {
            // ReadList wraps the repository call so a database failure becomes a failed result.
            return ReadList(() => _repository.GetAll());
        }

        public OperationResult<IReadOnlyList<Person>> GetByRole(PersonRole role)
        {
            // Filtering happens in SQL (WHERE role = ...), not by loading everybody into memory.
            return ReadList(() => _repository.GetByRole(role));
        }

        public OperationResult<IReadOnlyList<Person>> Search(string term)
        {
            // Extension feature. An empty search term would match everything, so it is rejected with
            // a message instead.
            if (string.IsNullOrWhiteSpace(term))
            {
                return OperationResult<IReadOnlyList<Person>>.Fail("Please enter some text to search for.");
            }
            return ReadList(() => _repository.Search(term));
        }

        // ---- Update ----

        /// <inheritdoc />
        public OperationResult UpdatePerformer(int personId, string name, string telephone, string email,
                                               decimal fee, IEnumerable<string> genres)
        {
            // Edit = validate the new values, load the existing record, apply the changes through the
            // entity's validating setters, then save. The e-mail check passes the person's own ID so
            // they can keep their current address.
            string? error = FirstError(
                ValidateName(name), ValidateTelephone(telephone), ValidateEmail(email, personId),
                ValidateFee(fee), ValidateGenres(genres));
            if (error != null)
            {
                return OperationResult.Fail(error);
            }

            OperationResult<Performer> found = FindOfType<Performer>(personId);
            if (!found.Success)
            {
                return OperationResult.Fail(found.Message);
            }

            // FindOfType also confirms the record really is a Performer, so a Crew record can never be
            // edited through the performer screen.
            Performer performer = found.Value!;
            return SaveChanges(performer, () =>
            {
                performer.Name = name;
                performer.Telephone = telephone;
                performer.Email = email;
                performer.Fee = fee;
                performer.SetGenres(genres);
            });
        }

        /// <inheritdoc />
        public OperationResult UpdateCrew(int personId, string name, string telephone, string email,
                                          decimal hourlyRate, EmploymentType employment, int weeklyHours)
        {
            // Same steps as UpdatePerformer. SetEmployment changes the type and hours together so the
            // FullTime / PartTime rule is checked on the pair.
            string? error = FirstError(
                ValidateName(name), ValidateTelephone(telephone), ValidateEmail(email, personId),
                ValidateHourlyRate(hourlyRate), ValidateWeeklyHours(employment, weeklyHours));
            if (error != null)
            {
                return OperationResult.Fail(error);
            }

            OperationResult<Crew> found = FindOfType<Crew>(personId);
            if (!found.Success)
            {
                return OperationResult.Fail(found.Message);
            }

            Crew crew = found.Value!;
            return SaveChanges(crew, () =>
            {
                crew.Name = name;
                crew.Telephone = telephone;
                crew.Email = email;
                crew.HourlyRate = hourlyRate;
                crew.SetEmployment(employment, weeklyHours);
            });
        }

        /// <inheritdoc />
        public OperationResult UpdateVendor(int personId, string name, string telephone, string email,
                                            string stallName, IEnumerable<string> categories)
        {
            // Same steps as UpdatePerformer, with the stall name and the category list.
            string? error = FirstError(
                ValidateName(name), ValidateTelephone(telephone), ValidateEmail(email, personId),
                ValidateStallName(stallName), ValidateCategories(categories));
            if (error != null)
            {
                return OperationResult.Fail(error);
            }

            OperationResult<Vendor> found = FindOfType<Vendor>(personId);
            if (!found.Success)
            {
                return OperationResult.Fail(found.Message);
            }

            Vendor vendor = found.Value!;
            return SaveChanges(vendor, () =>
            {
                vendor.Name = name;
                vendor.Telephone = telephone;
                vendor.Email = email;
                vendor.StallName = stallName;
                vendor.SetCategories(categories);
            });
        }

        // ---- Delete ----

        /// <inheritdoc />
        public OperationResult Delete(int personId)
        {
            // Load first so the success message can name who was deleted, and so a missing ID gives a
            // clear message. The second check covers the rare case of the row disappearing in between.
            try
            {
                Person? person = _repository.GetById(personId);
                if (person == null)
                {
                    return OperationResult.Fail($"No record found with ID {personId}.");
                }

                // Another user could have deleted the row in the meantime, so check the result too.
                if (!_repository.Delete(personId))
                {
                    return OperationResult.Fail($"No record found with ID {personId}.");
                }
                return OperationResult.Ok($"Deleted {person.Role} '{person.Name}' (ID {personId}).");
            }
            catch (DataAccessException ex)
            {
                return OperationResult.Fail(ex.Message);
            }
        }

        // ---- Extension: cost estimate report ----

        public OperationResult<IReadOnlyList<CostSummaryLine>> GetCostSummary()
        {
            // Extension feature. The report is built from the ordinary person objects, so no new SQL
            // is needed: the business logic is reused.
            try
            {
                IReadOnlyList<Person> everybody = _repository.GetAll();

                // One line per role, including roles with nobody in them.
                // EstimateCost() is polymorphic: each subclass calculates its own cost.
                List<CostSummaryLine> lines = new List<CostSummaryLine>();
                foreach (PersonRole role in Enum.GetValues(typeof(PersonRole)))
                {
                    List<Person> inRole = everybody.Where(p => p.Role == role).ToList();
                    // POLYMORPHISM in action: the same call, EstimateCost(), runs different code depending on
                    // whether the object is a Performer, a Crew member or a Vendor.
                    decimal total = inRole.Sum(p => p.EstimateCost());
                    lines.Add(new CostSummaryLine(role, inRole.Count, total));
                }
                return OperationResult<IReadOnlyList<CostSummaryLine>>.Ok(lines);
            }
            catch (DataAccessException ex)
            {
                return OperationResult<IReadOnlyList<CostSummaryLine>>.Fail(ex.Message);
            }
        }

        // ==================================================================
        // Private helpers
        // ==================================================================

        /// <summary>Returns the first non-null error message, or null when everything is valid.</summary>
        private static string? FirstError(params string?[] errors)
        {
            // Returns the first message that is not null. The caller passes the validators' results in
            // field order, so the user is told about the earliest problem first.
            return errors.FirstOrDefault(e => e != null);
        }

        /// <summary>Builds a new entity with the factory and saves it, translating failures to results.</summary>
        private OperationResult<int> Save(Func<Person> createPerson, string label)
        {
            // Shared by the three Add methods. It also catches ArgumentException: if a model rule
            // rejected a value that the validators let through, the user still gets a message.
            try
            {
                Person person = createPerson();
                int newId = _repository.Add(person);
                return OperationResult<int>.Ok(newId, $"{label} '{person.Name}' added with ID {newId}.");
            }
            catch (ArgumentException ex)
            {
                // A model rule rejected a value that the validators let through (defence in depth).
                return OperationResult<int>.Fail(ex.Message);
            }
            catch (DataAccessException ex)
            {
                return OperationResult<int>.Fail(ex.Message);
            }
        }

        /// Applies the edits to the loaded entity and saves them.
        private OperationResult SaveChanges(Person person, Action applyChanges)
        {
            // Shared by the three Update methods: apply the edits to the loaded object, then save it.
            // If a setter rejects a value, nothing is written to the database.
            try
            {
                applyChanges();
                if (!_repository.Update(person))
                {
                    return OperationResult.Fail($"No record found with ID {person.PersonId}.");
                }
                return OperationResult.Ok($"{person.Role} '{person.Name}' (ID {person.PersonId}) updated.");
            }
            catch (ArgumentException ex)
            {
                return OperationResult.Fail(ex.Message);
            }
            catch (DataAccessException ex)
            {
                return OperationResult.Fail(ex.Message);
            }
        }

        /// Loads a person and checks they have the expected role (for example Performer).
        private OperationResult<T> FindOfType<T>(int personId) where T : Person
        {
            // A generic helper (T is Performer, Crew or Vendor): loads the record and checks its role
            // matches the screen being used, returning a clear message when it does not.
            try
            {
                Person? person = _repository.GetById(personId);
                if (person == null)
                {
                    return OperationResult<T>.Fail($"No record found with ID {personId}.");
                }
                if (person is not T typed)
                {
                    return OperationResult<T>.Fail($"Record {personId} is a {person.Role}, which does not match this edit.");
                }
                return OperationResult<T>.Ok(typed);
            }
            catch (DataAccessException ex)
            {
                return OperationResult<T>.Fail(ex.Message);
            }
        }

        /// Runs a repository read and wraps the list (or the failure) in a result.
        private static OperationResult<IReadOnlyList<Person>> ReadList(Func<IReadOnlyList<Person>> read)
        {
            // Takes the repository call as a function so the try/catch is written once, not four times.
            try
            {
                return OperationResult<IReadOnlyList<Person>>.Ok(read());
            }
            catch (DataAccessException ex)
            {
                return OperationResult<IReadOnlyList<Person>>.Fail(ex.Message);
            }
        }
    }
}
