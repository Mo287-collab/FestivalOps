#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace FestivalOps.Models
{

    public static class FieldRules
    {
        // ---- Limits (they match the column sizes in databasescheme.sql) ----
        public const int MaxNameLength = 100;
        public const int MaxTelephoneLength = 20;
        public const int MinTelephoneDigits = 7;
        public const int MaxEmailLength = 255;
        public const int MaxTagLength = 50;          // one genre or product category

        // ---- Collection rules: "more than one" is allowed, but at least one is required ----
        public const int MinGenres = 1;
        public const int MinCategories = 1;

        // ---- Crew weekly-hours ranges from the brief ----
        public const int FullTimeMinHours = 25;
        public const int FullTimeMaxHours = 40;
        public const int PartTimeMinHours = 1;
        public const int PartTimeMaxHours = 24;

        // ---- Money limits (they match DECIMAL(10,2) and DECIMAL(8,2)) ----
        public const decimal MaxFee = 99999999.99m;
        public const decimal MaxHourlyRate = 999999.99m;

        // A deliberately simple e-mail check: something@something.something, no spaces.
        private static readonly Regex EmailPattern =
            new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

        /// A name must not be blank and must fit the database column.
        /// name="value">The text to check.
        /// <returns>null when the value is valid, otherwise the message to show the user.</returns>
        public static string? NameError(string? value)
        {
            // Trim first so a name of only spaces counts as empty.
            if (string.IsNullOrWhiteSpace(value))
            {
                return "Name cannot be empty.";
            }
            if (value.Trim().Length > MaxNameLength)
            {
                return $"Name must be at most {MaxNameLength} characters.";
            }
            return null;
        }

        
        /// A telephone number may only contain digits, spaces and + - ( ),
        /// and needs a minimum number of digits. It is text, not a number,
        /// so leading zeros and a leading + survive.
        /// <param name="value">The text to check.</param>
        /// <returns>null when the value is valid, otherwise the message to show the user.</returns>
        public static string? TelephoneError(string? value)
        {
            // Digits are counted separately from the allowed punctuation, so "+44 (0)20 7946 0000" is
            // accepted but "call me" is not.
            if (string.IsNullOrWhiteSpace(value))
            {
                return "Telephone cannot be empty.";
            }

            string text = value.Trim();
            if (text.Length > MaxTelephoneLength)
            {
                return $"Telephone must be at most {MaxTelephoneLength} characters.";
            }

            int digits = 0;
            foreach (char c in text)
            {
                if (c >= '0' && c <= '9')
                {
                    digits++;
                }
                else if (" +-()".IndexOf(c) < 0)
                {
                    return "Telephone may contain only digits, spaces and + - ( ).";
                }
            }

            if (digits < MinTelephoneDigits)
            {
                return $"Telephone must contain at least {MinTelephoneDigits} digits.";
            }
            return null;
        }

        /// An e-mail must look like name@domain.tld. Uniqueness is checked by the service.
        /// name="value">The text to check.
        /// null when the value is valid, otherwise the message to show the user.
        public static string? EmailError(string? value)
        {
            // A simple pattern is enough here; a perfect e-mail validator would be far more complex.
            if (string.IsNullOrWhiteSpace(value))
            {
                return "Email cannot be empty.";
            }

            string text = value.Trim();
            if (text.Length > MaxEmailLength)
            {
                return $"Email must be at most {MaxEmailLength} characters.";
            }
            if (!EmailPattern.IsMatch(text))
            {
                return "Email must look like name@example.com.";
            }
            return null;
        }

        /// A vendor's stall (trading) name must not be blank.
        /// <param name="value">The text to check.</param>
        /// <returns>null when the value is valid, otherwise the message to show the user.</returns>
        public static string? StallNameError(string? value)
        {
            // Same idea as NameError, but with its own message so the user knows which field failed.
            if (string.IsNullOrWhiteSpace(value))
            {
                return "Stall name cannot be empty.";
            }
            if (value.Trim().Length > MaxNameLength)
            {
                return $"Stall name must be at most {MaxNameLength} characters.";
            }
            return null;
        }

        /// <summary>A performer's fee must be between 0 and MaxFee with at most two decimal places.</summary>
        /// <param name="value">The amount in pounds.</param>
        /// <returns>null when the value is valid, otherwise the message to show the user.</returns>
        public static string? FeeError(decimal value)
        {
            // Delegates to the shared money check with the fee's own label and limit.
            return MoneyError("Fee", value, MaxFee);
        }

        /// <summary>A crew member's hourly rate must be between 0 and MaxHourlyRate with at most two decimal places.</summary>
        /// <param name="value">The amount in pounds per hour.</param>
        /// <returns>null when the value is valid, otherwise the message to show the user.</returns>
        public static string? HourlyRateError(decimal value)
        {
            // Same shared check, with the hourly-rate label and the smaller DECIMAL(8,2) limit.
            return MoneyError("Hourly rate", value, MaxHourlyRate);
        }

        /// <summary>
        /// Cross-field rule: the allowed weekly hours depend on the employment type
        /// (FullTime 25-40, PartTime 1-24). Because it depends on two values, it is
        /// validated for the pair, never for the hours alone.
        /// </summary>
        /// <param name="type">FullTime or PartTime.</param>
        /// <param name="hours">Hours worked per week.</param>
        /// <returns>null when the value is valid, otherwise the message to show the user.</returns>
        public static string? WeeklyHoursError(EmploymentType type, int hours)
        {
            // The minimum and maximum are chosen from the employment type first, then the hours are
            // compared with that range.
            int min = type == EmploymentType.FullTime ? FullTimeMinHours : PartTimeMinHours;
            int max = type == EmploymentType.FullTime ? FullTimeMaxHours : PartTimeMaxHours;

            if (hours < min || hours > max)
            {
                return $"{type} crew must work between {min} and {max} hours per week.";
            }
            return null;
        }

        /// <summary>
        /// Validates a list of genres or product categories: at least minCount
        /// distinct, non-blank items, each short enough for the database.
        /// "label" is only used to build the message (for example "genre").
        /// </summary>
        /// <param name="items">The genres or categories entered (may be null).</param>
        /// <param name="minCount">The smallest number of distinct items allowed.</param>
        /// <returns>null when the value is valid, otherwise the message to show the user.</returns>
        /// <param name="label">A word for the items used in the message, such as "genre".</param>
        public static string? TagListError(IEnumerable<string>? items, string label, int minCount)
        {
            // Normalise first, so "Rock, rock, ," counts as ONE genre, then check the count.
            List<string> tags = NormaliseTags(items);

            if (tags.Count < minCount)
            {
                return $"At least {minCount} {label} is required.";
            }
            foreach (string tag in tags)
            {
                if (tag.Length > MaxTagLength)
                {
                    return $"Each {label} must be at most {MaxTagLength} characters.";
                }
            }
            return null;
        }

        /// <summary>
        /// Cleans a list of genres or categories: trims each item, drops blanks and
        /// removes duplicates ignoring letter case (the first spelling wins).
        /// </summary>
        /// <param name="items">The raw items (may be null).</param>
        /// <returns>A new list with blanks and duplicates removed; never null.</returns>
        public static List<string> NormaliseTags(IEnumerable<string>? items)
        {
            // Using OrdinalIgnoreCase in the HashSet makes "Rock" and "rock" the same item.
            List<string> result = new List<string>();
            if (items == null)
            {
                return result;
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in items)
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }
                string tag = raw.Trim();
                if (seen.Add(tag))
                {
                    result.Add(tag);
                }
            }
            return result;
        }

        // Shared money check: not negative, not above the column limit, max 2 decimal places.
        private static string? MoneyError(string label, decimal value, decimal max)
        {
            // Checks in order: negative, too large for the column, too many decimal places.
            if (value < 0)
            {
                return $"{label} cannot be negative.";
            }
            if (value > max)
            {
                return $"{label} cannot be more than {max:0.00}.";
            }
            if (decimal.Round(value, 2) != value)
            {
                return $"{label} can have at most two decimal places.";
            }
            return null;
        }
    }
}
