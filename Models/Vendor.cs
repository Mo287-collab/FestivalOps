#nullable enable
using System.Collections.Generic;

namespace FestivalOps.Models
{
    /// <summary>
    /// A food or merchandise vendor. Extra data: the stall (trading) name and
    /// one or more product categories.
    /// </summary>
    public class Vendor : Person
    {
        private string _stallName = "";
        private readonly List<string> _categories = new List<string>();

        public Vendor(int personId, string name, string telephone, string email,
                      string stallName, IEnumerable<string> categories)
            : base(personId, name, telephone, email)
        {
            // Both the stall name and the category list go through their validating members.
            StallName = stallName;
            SetCategories(categories);
        }

        /// <summary>A vendor's role is always Vendor.</summary>
        public override PersonRole Role
        {
            get { return PersonRole.Vendor; }
        }

        /// <summary>The stall or trading name (cannot be blank).</summary>
        public string StallName
        {
            get { return _stallName; }
            set
            {
                Check(FieldRules.StallNameError(value));
                _stallName = value.Trim();
            }
        }

        /// <summary>The product categories as a read-only view (change them with SetCategories).</summary>
        public IReadOnlyList<string> Categories
        {
            get { return _categories.AsReadOnly(); }
        }

        /// <summary>Replaces all categories (at least one is required; duplicates are removed).</summary>
        /// <param name="categories">The new product categories.</param>
        /// <exception cref="System.ArgumentException">Thrown when fewer than one distinct category is supplied.</exception>
        public void SetCategories(IEnumerable<string> categories)
        {
            Check(FieldRules.TagListError(categories, "product category", FieldRules.MinCategories));

            _categories.Clear();
            _categories.AddRange(FieldRules.NormaliseTags(categories));
        }

        /// <summary>Vendor-specific display lines.</summary>
        public override IReadOnlyList<string> GetRoleDetails()
        {
            return new List<string>
            {
                Line("Stall name", StallName),
                Line("Categories", string.Join(", ", _categories))
            };
        }

        /// <summary>
        /// Vendors rent a pitch rather than being paid, so they add no direct cost
        /// in this system (stall income is outside the scope of the brief).
        /// </summary>
        public override decimal EstimateCost()
        {
            return 0m;
        }
    }
}
