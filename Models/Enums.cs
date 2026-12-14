namespace FestivalOps.Models
{

    /// The three groups of people the festival system manages.
    /// The value is stored in the person.role column of the database.
    public enum PersonRole
    {
        Performer,   // artists and DJs
        Crew,        // stage, sound, lighting, security and volunteers
        Vendor       // food and merchandise stalls
    }


    /// How a crew member is employed. The allowed weekly hours depend on
    /// this value (see FieldRules.WeeklyHoursError).
    public enum EmploymentType
    {
        FullTime,
        PartTime
    }
}
