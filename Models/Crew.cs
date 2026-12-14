#nullable enable
using System.Collections.Generic;
using System.Globalization;

namespace FestivalOps.Models
{

    /// A crew member (stage, sound, lighting, security, volunteers).
    /// Extra data: hourly rate, employment type and weekly hours.
   
    public class Crew : Person
    {
        private decimal _hourlyRate;
        private EmploymentType _employment;
        private int _weeklyHours;

        public Crew(int personId, string name, string telephone, string email,
                    decimal hourlyRate, EmploymentType employment, int weeklyHours)
            : base(personId, name, telephone, email)
        {
            // Hours are set through SetEmployment, never directly, so the type/hours rule always runs.
            HourlyRate = hourlyRate;
            SetEmployment(employment, weeklyHours);
        }

        /// A crew member's role is always Crew.
        public override PersonRole Role
        {
            get { return PersonRole.Crew; }
        }

        /// he hourly rate in pounds (validated on every change).
        public decimal HourlyRate
        {
            get { return _hourlyRate; }
            set
            {
                Check(FieldRules.HourlyRateError(value));
                _hourlyRate = value;
            }
        }

        /// FullTime or PartTime. Change it with SetEmployment.
        public EmploymentType Employment
        {
            get { return _employment; }
        }

        /// Weekly hours. Change it with SetEmployment
        public int WeeklyHours
        {
            get { return _weeklyHours; }
        }

        
        /// Sets the employment type and weekly hours together. They are one method
        /// because the rule links them (FullTime 25-40, PartTime 1-24): two separate
        /// setters could never check the pair consistently.
        /// </summary>
        /// <param name="employment">FullTime or PartTime.</param>
        /// <param name="weeklyHours">Hours per week, which must suit the employment type.</param>
        /// <exception cref="System.ArgumentException">Thrown when the hours are outside the allowed range.</exception>
        public void SetEmployment(EmploymentType employment, int weeklyHours)
        {
            Check(FieldRules.WeeklyHoursError(employment, weeklyHours));

            _employment = employment;
            _weeklyHours = weeklyHours;
        }

        /// Crew-specific display lines.
        public override IReadOnlyList<string> GetRoleDetails()
        {
            return new List<string>
            {
                Line("Hourly rate", Money(HourlyRate)),
                Line("Employment", Employment.ToString()),
                Line("Weekly hours", WeeklyHours.ToString(CultureInfo.InvariantCulture)),
                Line("Weekly cost", Money(EstimateCost()))
            };
        }

        
        /// Estimated cost of one working week: hourly rate multiplied by weekly hours.
        /// (Assumption: the crew are engaged for one working week around the festival.)
        
        public override decimal EstimateCost()
        {
            return HourlyRate * WeeklyHours;
        }
    }
}
