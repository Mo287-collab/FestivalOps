#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace FestivalOps.Models
{
    /// <summary>
    /// Abstract base class for everybody the festival manages. It holds the
    /// fields common to all roles (PersonID, Name, Telephone, Email, Role).
    ///
    /// OOP concepts demonstrated here:
    ///   * Encapsulation  - fields are private; properties validate every change.
    ///   * Abstraction    - Role, GetRoleDetails and EstimateCost are abstract.
    ///   * Inheritance    - Performer, Crew and Vendor extend this class.
    ///   * Polymorphism   - callers use Person and the right subclass code runs.
    /// </summary>
    public abstract class Person
    {
        // Private state: nothing outside this class can bypass the validation.
        private int _personId;
        private string _name = "";
        private string _telephone = "";
        private string _email = "";

        /// <summary>
        /// Creates a person. Pass 0 as personId for a new person that has not been
        /// saved yet; the database generates the real ID (see AssignId).
        /// </summary>
        protected Person(int personId, string name, string telephone, string email)
        {
            _personId = personId;

            // Go through the properties so the validation rules always run.
            Name = name;
            Telephone = telephone;
            Email = email;
        }

        /// <summary>The unique ID (0 until the person has been saved). Read-only for callers.</summary>
        public int PersonId
        {
            get { return _personId; }
        }

        /// <summary>The person's name (cannot be blank).</summary>
        public string Name
        {
            get { return _name; }
            set
            {
                Check(FieldRules.NameError(value));
                _name = value.Trim();
            }
        }

        /// <summary>The telephone number, stored as text.</summary>
        public string Telephone
        {
            get { return _telephone; }
            set
            {
                Check(FieldRules.TelephoneError(value));
                _telephone = value.Trim();
            }
        }

        /// <summary>The e-mail address (format checked here, uniqueness checked by the service).</summary>
        public string Email
        {
            get { return _email; }
            set
            {
                Check(FieldRules.EmailError(value));
                _email = value.Trim();
            }
        }

        /// <summary>
        /// The role is decided by the subclass, so it can never disagree with the
        /// object's real type (there is no setter to get out of sync).
        /// </summary>
        public abstract PersonRole Role { get; }

        /// <summary>
        /// Role-specific lines for display (for example the fee and genres).
        /// Each subclass supplies its own version: this is the polymorphic part.
        /// </summary>
        public abstract IReadOnlyList<string> GetRoleDetails();

        /// <summary>
        /// The estimated cost of this person to the festival. Each role calculates
        /// it differently (fee, weekly wage, or nothing), again via polymorphism.
        /// </summary>
        public abstract decimal EstimateCost();

        /// <summary>
        /// Template method: builds the common lines and then appends the role-specific
        /// lines. The View only prints these strings, so no Console code lives in the model.
        /// </summary>
        public IReadOnlyList<string> ToDisplayLines()
        {
            // The common lines come first; GetRoleDetails() (abstract) adds the lines of the real
            // subclass. Calling an abstract method from here is the Template Method pattern.
            List<string> lines = new List<string>
            {
                Line("ID", PersonId.ToString(CultureInfo.InvariantCulture)),
                Line("Role", Role.ToString()),
                Line("Name", Name),
                Line("Telephone", Telephone),
                Line("Email", Email)
            };
            lines.AddRange(GetRoleDetails());
            return lines;
        }

        /// <summary>
        /// Called once by the repository after the database has generated the ID.
        /// It is internal, so only code inside this application can call it, and it
        /// refuses to change an ID that has already been assigned.
        /// </summary>
        internal void AssignId(int personId)
        {
            // Guard clauses: an ID can be assigned once, and only to a positive number.
            if (_personId != 0)
            {
                throw new InvalidOperationException("This person already has an ID.");
            }
            if (personId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(personId), "An ID must be positive.");
            }
            _personId = personId;
        }

        /// <summary>Turns a FieldRules error message into an exception (does nothing when valid).</summary>
        protected static void Check(string? error)
        {
            // Bridges the two styles: FieldRules returns messages, the model throws exceptions.
            if (error != null)
            {
                throw new ArgumentException(error);
            }
        }

        /// <summary>Formats money for display, for example £4,500.00.</summary>
        protected static string Money(decimal amount)
        {
            return "£" + amount.ToString("N2", CultureInfo.InvariantCulture);
        }

        /// <summary>Formats one "Label: value" line with aligned columns.</summary>
        protected static string Line(string label, string value)
        {
            return (label + ":").PadRight(14) + value;
        }
    }
}
