#nullable enable
using System.Collections.Generic;
using FestivalOps.Models;

namespace FestivalOps.Services
{
    /// <summary>
    /// The contract of the Business layer, as seen by the Controller.
    /// The controller never touches the repository or SQL; it only talks to this interface
    public interface IPersonService
    {
        // Field validators: let the controller re-prompt instead of failing at the end 
        // Each returns null when the value is valid, otherwise a message for the user.
        string? ValidateName(string? name);

        ///Checks a telephone number (allowed characters and minimum digits).
        string? ValidateTelephone(string? telephone);

     
        /// Checks the e-mail format AND that no other person already uses it
        /// (this one asks the database, so it can also report a database failure).
        string? ValidateEmail(string? email, int? excludePersonId);


        string? ValidateStallName(string? stallName);

        /// Checks a performer's fee (not negative, within limits, two decimal places).
        /// The amount in pounds.
        /// null when valid, otherwise the error message to display.
        string? ValidateFee(decimal fee);

        /// Checks a crew member's hourly rate (same rules as the fee).
        ///The amount in pounds per hour.
        ///null when valid, otherwise the error message to display.
        string? ValidateHourlyRate(decimal hourlyRate);

        
        /// Checks the weekly hours against the employment type: FullTime must be 25-40,
        /// PartTime must be 1-24. The two values are checked together.
        /// FullTime or PartTime. The hours per week
        /// null when valid, otherwise the error message to display.
        string? ValidateWeeklyHours(EmploymentType employment, int weeklyHours);
        string? ValidateGenres(IEnumerable<string>? genres);

        /// Checks a vendor's product-category list (at least one category).
        string? ValidateCategories(IEnumerable<string>? categories);


        /// Start-up check: can the application reach the database?
        /// A successful result, or a failed one whose message says how to fix the problem.
        OperationResult CheckConnection();

     
        /// Adds a performer. All fields are validated again here, and the e-mail must still be unique.
   
        OperationResult<int> AddPerformer(string name, string telephone, string email,
                                          decimal fee, IEnumerable<string> genres);

        /// Adds a crew member (hourly rate, employment type and weekly hours).
       
        OperationResult<int> AddCrew(string name, string telephone, string email,
                                     decimal hourlyRate, EmploymentType employment, int weeklyHours);

        /// Adds a vendor (stall name and product categories).
        OperationResult<int> AddVendor(string name, string telephone, string email,
                                       string stallName, IEnumerable<string> categories);

        /// Finds one person by ID.
        OperationResult<Person> GetById(int personId);

        /// Returns every person, ordered by ID.
        OperationResult<IReadOnlyList<Person>> GetAll();

        /// Returns only the people with one role
         OperationResult<IReadOnlyList<Person>> GetByRole(PersonRole role);

        /// Changes an existing performer. The role cannot be changed.
   
        OperationResult UpdatePerformer(int personId, string name, string telephone, string email,
                                        decimal fee, IEnumerable<string> genres);

        /// Changes an existing crew member. The role cannot be changed.
        OperationResult UpdateCrew(int personId, string name, string telephone, string email,
                                   decimal hourlyRate, EmploymentType employment, int weeklyHours);

        /// Changes an existing vendor. The role cannot be changed.
        OperationResult UpdateVendor(int personId, string name, string telephone, string email,
                                     string stallName, IEnumerable<string> categories);

        
        /// Deletes a person and their role-specific rows. Asking the user to confirm is the
        /// controller's job; this method simply performs the deletion
        OperationResult Delete(int personId);

        // ---- Extension features ----

        /// Extension: finds people whose name or e-mail contains the text.
        OperationResult<IReadOnlyList<Person>> Search(string term);

        /// Extension: the estimated cost per role, using each class's own EstimateCost()
        /// One line per role, or a failed result if the database failed.
        OperationResult<IReadOnlyList<CostSummaryLine>> GetCostSummary();
    }
}
