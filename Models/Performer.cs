#nullable enable
using System.Collections.Generic;

namespace FestivalOps.Models
{
    /// <summary>
    /// An artist or DJ. Extra data: the fee and one or more genres.
    /// </summary>
    public class Performer : Person
    {
        private decimal _fee;
        private readonly List<string> _genres = new List<string>();

        /// <param name="personId">0 for a new performer that is not saved yet.</param>
        /// <param name="genres">One or more genres (blank/duplicate entries are cleaned).</param>
        /// <param name="name">The performer's name.</param>
        /// <param name="telephone">The telephone number.</param>
        /// <param name="email">The e-mail address.</param>
        /// <param name="fee">The performance fee in pounds.</param>
        public Performer(int personId, string name, string telephone, string email,
                         decimal fee, IEnumerable<string> genres)
            : base(personId, name, telephone, email)
        {
            // The base constructor validates the common fields; the properties below validate the rest.
            Fee = fee;
            SetGenres(genres);
        }

        /// <summary>A performer's role is always Performer.</summary>
        public override PersonRole Role
        {
            get { return PersonRole.Performer; }
        }

        /// <summary>The performance fee in pounds (validated on every change).</summary>
        public decimal Fee
        {
            get { return _fee; }
            set
            {
                Check(FieldRules.FeeError(value));
                _fee = value;
            }
        }

        /// <summary>
        /// The genres as a read-only view. Callers cannot add or remove items
        /// directly; they must use SetGenres, which enforces the rules.
        /// </summary>
        public IReadOnlyList<string> Genres
        {
            get { return _genres.AsReadOnly(); }
        }

        /// <summary>Replaces all genres (at least one is required; duplicates are removed).</summary>
        /// <param name="genres">The new genres.</param>
        /// <exception cref="System.ArgumentException">Thrown when fewer than one distinct genre is supplied.</exception>
        public void SetGenres(IEnumerable<string> genres)
        {
            Check(FieldRules.TagListError(genres, "genre", FieldRules.MinGenres));

            _genres.Clear();
            _genres.AddRange(FieldRules.NormaliseTags(genres));
        }

        /// <summary>Performer-specific display lines.</summary>
        public override IReadOnlyList<string> GetRoleDetails()
        {
            return new List<string>
            {
                Line("Fee", Money(Fee)),
                Line("Genres", string.Join(", ", _genres))
            };
        }

        /// <summary>A performer costs the festival their fee.</summary>
        public override decimal EstimateCost()
        {
            // A performer's cost to the festival is simply their fee.
            return Fee;
        }
    }
}
