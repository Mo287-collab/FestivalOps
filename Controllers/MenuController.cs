#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using FestivalOps.Models;
using FestivalOps.Services;
using FestivalOps.Views;

namespace FestivalOps.Controllers
{
    public class MenuController
    {

        // HOW THIS CLASS FITS THE ARCHITECTURE.
        //  User <-> ConsoleView <-> MenuController <-> PersonService <-> MySqlPersonRepository <-> MySQL
        //            (View: I/O)     (Controller)       (Business)        (Data Access: all SQL)
        private readonly IPersonService _service;
        private readonly IFestivalView _view;

        public MenuController(IPersonService service, IFestivalView view)
        {
            // Constructor injection: the real objects are created in Program.cs and passed in.
            // The null checks fail fast with a clear message if the wiring is ever wrong.
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _view = view ?? throw new ArgumentNullException(nameof(view));
        }

    
        // Main loop

        public void Run()
        {
            // Show the title banner once, when the program starts.
            _view.ShowBanner();
            OperationResult connection = _service.CheckConnection();
            if (!connection.Success)
            {
                _view.ShowError(connection.Message);
                return;
            }

            try
            {
                // The menu loop: show the menu, read a choice, run it, repeat until the user chooses 0.
                // "running" is the only state the loop needs.
                bool running = true;
                while (running)
                {
                    _view.ShowMenu();
                    // The choice is read as TEXT and compared with "1", "2", ... so letters, symbols or an
                    // empty line cannot cause a parsing exception (they fall through to the default case).
                    string choice = _view.Prompt("Enter your choice (0-7): ");

                    try
                    {
                        // Dispatch runs the chosen action and tells us whether to keep looping.
                        running = Dispatch(choice);
                    }
                    catch (EndOfStreamException)
                    {
                        throw;   // input closed: handled by the outer catch
                    }
                    catch (Exception ex)
                    {
                        // Last line of defence: an unexpected problem must never crash the program.
                        _view.ShowError("An unexpected problem occurred: " + ex.Message);
                    }
                }

                _view.ShowMessage("Thank you for using the Festival Operations System. Goodbye!");
            }
            catch (EndOfStreamException)
            {
                _view.ShowMessage("Input closed. Exiting.");
            }
        }

        /// Runs the chosen menu item. Returns false when the user wants to exit.
        private bool Dispatch(string choice)
        {
            // A switch on the text of the choice. Each case calls one private method, so this method
            // stays a simple router and each use case lives in its own small method.
            switch (choice)
            {
                case "1": AddRecord(); break;
                case "2": ViewAll(); break;
                case "3": ViewByRole(); break;
                case "4": EditRecord(); break;
                case "5": DeleteRecord(); break;
                case "6": SearchRecords(); break;
                case "7": ShowCostReport(); break;
                // Returning false is the signal that stops the loop in Run().
                case "0": return false;
                default:
                    // Anything else (letters, a blank line, 9, ...) is rejected politely and the menu appears again.
                    _view.ShowError("Invalid choice. Please enter a number from 0 to 7.");
                    break;
            }
            return true;
        }

  
        // Menu actions
        private void AddRecord()
        {
            // Step 1: find out which kind of record to add. The three roles have different extra
            // fields, so each role has its own method below.
            _view.ShowMessage("\n=== ADD A NEW RECORD ===");
            PersonRole? role = AskRole("Which type of record do you want to add?");
            if (role == null)
            {
                _view.ShowMessage("Add cancelled.");
                return;
            }

            // role.Value is safe to use here because null (the user cancelled) was handled above.
            switch (role.Value)
            {
                case PersonRole.Performer: AddPerformer(); break;
                case PersonRole.Crew: AddCrew(); break;
                case PersonRole.Vendor: AddVendor(); break;
            }
        }

        private void AddPerformer()
        {
            // Collect the fields one at a time. AskText keeps asking until the service's validator
            // accepts the answer, so the user corrects a mistake straight away instead of re-typing
            // the whole record at the end. Passing _service.ValidateName hands the method itself
            // over as the "check" to run (a delegate).
            // Common fields first, each re-asked until valid.
            string name = AskText("Name: ", _service.ValidateName);
            string telephone = AskText("Telephone: ", _service.ValidateTelephone);
            string email = AskText("Email: ", e => _service.ValidateEmail(e, null));

            // Role-specific fields.
            // Role-specific fields. The fee is a decimal (not a double) so money stays exact.
            decimal fee = AskDecimal("Fee in £ (for example 1500.50): ", _service.ValidateFee);
            // A performer can have several genres: the user types them comma-separated and the
            // service enforces the "at least one" rule from the brief.
            List<string> genres = AskList("Genres (comma-separated, at least one): ", _service.ValidateGenres);

            // Every field is valid, so ask the business layer to save. It validates again (defence in
            // depth) and checks the e-mail is still unique at the moment of saving.
            ShowResult(_service.AddPerformer(name, telephone, email, fee, genres));
        }

        private void AddCrew()
        {
            // Crew need an hourly rate plus an employment type and weekly hours. The allowed hours
            // depend on the type, so type and hours are asked as a pair.
            string name = AskText("Name: ", _service.ValidateName);
            string telephone = AskText("Telephone: ", _service.ValidateTelephone);
            string email = AskText("Email: ", e => _service.ValidateEmail(e, null));

            decimal rate = AskDecimal("Hourly rate in £ (for example 14.50): ", _service.ValidateHourlyRate);
            // null, null means there are no current values (this is a new record), so both answers
            // are required.
            (EmploymentType employment, int hours) = AskEmploymentAndHours(null, null);

            ShowResult(_service.AddCrew(name, telephone, email, rate, employment, hours));
        }

        private void AddVendor()
        {
            // Vendors have a stall (trading) name and one or more product categories.
            string name = AskText("Name: ", _service.ValidateName);
            string telephone = AskText("Telephone: ", _service.ValidateTelephone);
            string email = AskText("Email: ", e => _service.ValidateEmail(e, null));

            string stall = AskText("Stall name: ", _service.ValidateStallName);
            // Same idea as the performer's genres: typed as comma separated text, split into a list,
            // and checked by the service (at least one category is required).
            List<string> categories = AskList(
                "Product categories (comma-separated, at least one): ", _service.ValidateCategories);

            ShowResult(_service.AddVendor(name, telephone, email, stall, categories));
        }

        private void ViewAll()
        {
            // Ask the business layer for every record. A failure (for example the database going
            // down) comes back as a failed result, not as an exception.
            OperationResult<IReadOnlyList<Person>> result = _service.GetAll();
            if (!result.Success)
            {
                _view.ShowError(result.Message);
                return;
            }
            // The view prints each person using that person's own display lines (polymorphism).
            _view.ShowPeople("ALL RECORDS", result.Value!);
        }

        private void ViewByRole()
        {
            // The user picks one role and only people with that role are listed.
            _view.ShowMessage("\n=== VIEW BY ROLE ===");
            PersonRole? role = AskRole("Which role do you want to view?");
            if (role == null)
            {
                _view.ShowMessage("Cancelled.");
                return;
            }

            OperationResult<IReadOnlyList<Person>> result = _service.GetByRole(role.Value);
            if (!result.Success)
            {
                _view.ShowError(result.Message);
                return;
            }
            _view.ShowPeople(role.Value.ToString().ToUpperInvariant() + " RECORDS", result.Value!);
        }

        private void EditRecord()
        {
            // Edit flow: 1) ask for the ID, 2) load the record, 3) show it, 4) ask for each field with
            // the current value as the default, 5) save through the service.
            _view.ShowMessage("\n=== EDIT A RECORD ===");
            int? personId = AskPersonId("Enter the PersonID to edit (blank to cancel): ");
            if (personId == null)
            {
                _view.ShowMessage("Edit cancelled.");
                return;
            }

            // "ID not found" is handled gracefully: show the message and return to the menu.
            OperationResult<Person> found = _service.GetById(personId.Value);
            if (!found.Success)
            {
                _view.ShowError(found.Message);
                return;
            }

            Person person = found.Value!;
            _view.ShowPerson(person);
            _view.ShowMessage("Press Enter at any prompt to keep the current value.");

            // Which edit screen to show depends on the real type of the object.
            // The edit questions depend on the REAL type of the loaded object (polymorphism).
            switch (person)
            {
                case Performer performer: EditPerformer(performer); break;
                case Crew crew: EditCrew(crew); break;
                case Vendor vendor: EditVendor(vendor); break;
            }
        }

        private void EditPerformer(Performer p)
        {
            // Pressing Enter keeps the current value, so only the fields the user wants to change
            // need to be typed.
            string name = AskTextKeep("Name", p.Name, _service.ValidateName);
            string telephone = AskTextKeep("Telephone", p.Telephone, _service.ValidateTelephone);
            // Passing the person's own ID tells the validator to ignore this person's current e-mail:
            // they may keep their own address but cannot take somebody else's.
            string email = AskTextKeep("Email", p.Email, e => _service.ValidateEmail(e, p.PersonId));
            decimal fee = AskDecimalKeep("Fee in £", p.Fee, _service.ValidateFee);
            List<string> genres = AskListKeep("Genres", p.Genres, _service.ValidateGenres);

            // Save through the service, which re-checks the rules and updates the parent row and the
            // child rows together in one transaction.
            ShowResult(_service.UpdatePerformer(p.PersonId, name, telephone, email, fee, genres));
        }

        private void EditCrew(Crew c)
        {
            // Crew edit: the employment type and weekly hours are changed together because the
            // hours rule depends on the type.
            string name = AskTextKeep("Name", c.Name, _service.ValidateName);
            string telephone = AskTextKeep("Telephone", c.Telephone, _service.ValidateTelephone);
            string email = AskTextKeep("Email", c.Email, e => _service.ValidateEmail(e, c.PersonId));
            decimal rate = AskDecimalKeep("Hourly rate in £", c.HourlyRate, _service.ValidateHourlyRate);
            (EmploymentType employment, int hours) = AskEmploymentAndHours(c.Employment, c.WeeklyHours);

            ShowResult(_service.UpdateCrew(c.PersonId, name, telephone, email, rate, employment, hours));
        }

        private void EditVendor(Vendor v)
        {
            // Vendor edit: the stall name and the category list can change; the role itself never can.
            string name = AskTextKeep("Name", v.Name, _service.ValidateName);
            string telephone = AskTextKeep("Telephone", v.Telephone, _service.ValidateTelephone);
            string email = AskTextKeep("Email", v.Email, e => _service.ValidateEmail(e, v.PersonId));
            string stall = AskTextKeep("Stall name", v.StallName, _service.ValidateStallName);
            List<string> categories = AskListKeep("Product categories", v.Categories, _service.ValidateCategories);

            ShowResult(_service.UpdateVendor(v.PersonId, name, telephone, email, stall, categories));
        }

        private void DeleteRecord()
        {
            // Delete flow: ask for the ID, show the record, ask for confirmation, then delete.
            // Showing the record first lets the user check they picked the right one.
            _view.ShowMessage("\n=== DELETE A RECORD ===");
            int? personId = AskPersonId("Enter the PersonID to delete (blank to cancel): ");
            if (personId == null)
            {
                _view.ShowMessage("Delete cancelled.");
                return;
            }

            OperationResult<Person> found = _service.GetById(personId.Value);
            if (!found.Success)
            {
                _view.ShowError(found.Message);
                return;
            }

            // Show what is about to be removed, then require an explicit confirmation.
            Person person = found.Value!;
            _view.ShowPerson(person);
            // Confirm keeps asking until the user answers y or n, so a typing slip cannot delete
            // a record by accident.
            bool confirmed = _view.Confirm(
                $"Delete {person.Role} '{person.Name}' (ID {person.PersonId})? This cannot be undone (y/n): ");

            if (!confirmed)
            {
                _view.ShowMessage("Deletion cancelled. Nothing was changed.");
                return;
            }
            // Only reached after an explicit "y". The service removes the person and, through
            // ON DELETE CASCADE in the schema, their role specific rows as well.
            ShowResult(_service.Delete(person.PersonId));
        }

        private void SearchRecords()
        {
            // Extension feature: partial match search by name or e-mail (done in SQL with LIKE,
            // see the repository).
            _view.ShowMessage("\n=== SEARCH ===");
            string term = _view.Prompt("Enter part of a name or email: ");

            OperationResult<IReadOnlyList<Person>> result = _service.Search(term);
            if (!result.Success)
            {
                _view.ShowError(result.Message);
                return;
            }
            _view.ShowPeople("SEARCH RESULTS FOR '" + term + "'", result.Value!);
        }

        private void ShowCostReport()
        {
            // Extension feature: totals the estimated cost per role, using each class's own
            // EstimateCost() (polymorphism).
            OperationResult<IReadOnlyList<CostSummaryLine>> result = _service.GetCostSummary();
            if (!result.Success)
            {
                _view.ShowError(result.Message);
                return;
            }
            _view.ShowCostSummary(result.Value!);
        }


        // Input helpers: loop until the user gives a valid value     
        /// Shows a success or an error message depending on the result.
        private void ShowResult(OperationResult result)
        {
            // One place decides how success and failure look, so every action is consistent.
            if (result.Success)
            {
                _view.ShowSuccess(result.Message);
            }
            else
            {
                _view.ShowError(result.Message);
            }
        }

        /// Shows a success or an error message for a result that carries a value.
        private void ShowResult<T>(OperationResult<T> result)
        {
            if (result.Success)
            {
                _view.ShowSuccess(result.Message);
            }
            else
            {
                _view.ShowError(result.Message);
            }
        }

        /// Asks for text and repeats until the validator accepts it.
        private string AskText(string prompt, Func<string?, string?> validator)
        {
            // The loop only ends when the validator returns null (meaning "valid"). Each failed
            // attempt shows the validator's message and asks again.
            while (true)
            {
                string input = _view.Prompt(prompt);
                string? error = validator(input);
                if (error == null)
                {
                    return input;
                }
                _view.ShowError(error);
            }
        }

        private string AskTextKeep(string label, string current, Func<string?, string?> validator)
        {
            // Same as AskText, but an empty answer means "keep the current value".
            while (true)
            {
                string input = _view.Prompt($"{label} [{current}]: ");
                if (input.Length == 0)
                {
                    return current;
                }
                string? error = validator(input);
                if (error == null)
                {
                    return input;
                }
                _view.ShowError(error);
            }
        }

        /// Asks for a money amount (decimal) and repeats until it parses and validates.
        private decimal AskDecimal(string prompt, Func<decimal, string?> validator)
        {
            while (true)
            {
                string input = _view.Prompt(prompt);
                if (!TryParseDecimal(input, out decimal value))
                {
                    _view.ShowError("Please enter a number such as 1500.50.");
                    continue;
                }
                string? error = validator(value);
                if (error == null)
                {
                    return value;
                }
                _view.ShowError(error);
            }
        }

        /// Like AskDecimal, but Enter keeps the current value.
        private decimal AskDecimalKeep(string label, decimal current, Func<decimal, string?> validator)
        {
            // The same two checks as AskDecimal, with Enter keeping the current amount.
            while (true)
            {
                string input = _view.Prompt(
                    $"{label} [{current.ToString("N2", CultureInfo.InvariantCulture)}]: ");
                if (input.Length == 0)
                {
                    return current;
                }
                if (!TryParseDecimal(input, out decimal value))
                {
                    _view.ShowError("Please enter a number such as 1500.50.");
                    continue;
                }
                string? error = validator(value);
                if (error == null)
                {
                    return value;
                }
                _view.ShowError(error);
            }
        }

        /// Asks for a comma-separated list and repeats until the validator accepts it.
        private List<string> AskList(string prompt, Func<IEnumerable<string>?, string?> validator)
        {
            // The user types one line such as "Rock, Jazz"; SplitList turns it into a clean list
            // before the validator sees it.
            while (true)
            {
                List<string> items = SplitList(_view.Prompt(prompt));
                string? error = validator(items);
                if (error == null)
                {
                    return items;
                }
                _view.ShowError(error);
            }
        }

        /// Like AskList, but Enter keeps the current list.
        private List<string> AskListKeep(string label, IReadOnlyList<string> current,
                                         Func<IEnumerable<string>?, string?> validator)
        {
            // Enter keeps the existing list unchanged; typing a new list REPLACES the old one.
            while (true)
            {
                string input = _view.Prompt($"{label} [{string.Join(", ", current)}] (comma-separated): ");
                if (input.Length == 0)
                {
                    return current.ToList();
                }
                List<string> items = SplitList(input);
                string? error = validator(items);
                if (error == null)
                {
                    return items;
                }
                _view.ShowError(error);
            }
        }

        
        /// Asks for the employment type and weekly hours together, because the allowed
        /// hours depend on the type. If the pair is invalid, both are asked again.
        /// Pass the current values when editing (Enter keeps them), or null when adding.
      
        private (EmploymentType, int) AskEmploymentAndHours(EmploymentType? currentType, int? currentHours)
        {
            // The two values are validated TOGETHER because the allowed range depends on the type
            // (FullTime 25-40, PartTime 1-24). If the pair is invalid, both are asked again so the
            // user can fix whichever one was wrong.
            while (true)
            {
                EmploymentType employment = AskEmploymentType(currentType);
                int hours = AskWholeNumber("Weekly hours", currentHours);

                string? error = _service.ValidateWeeklyHours(employment, hours);
                if (error == null)
                {
                    return (employment, hours);
                }
                _view.ShowError(error + " Please enter the employment type and hours again.");
            }
        }

        private EmploymentType AskEmploymentType(EmploymentType? current)
        {
            // Accepts FullTime / PartTime in any letter case, plus the short forms full, part, f, p.
            while (true)
            {
                string prompt = current == null
                    ? "Employment type (FullTime/PartTime): "
                    : $"Employment type (FullTime/PartTime) [{current}]: ";
                string input = _view.Prompt(prompt);

                if (input.Length == 0 && current != null)
                {
                    return current.Value;
                }

                string normalised = input.ToLowerInvariant();
                if (normalised == "fulltime" || normalised == "full" || normalised == "f")
                {
                    return EmploymentType.FullTime;
                }
                if (normalised == "parttime" || normalised == "part" || normalised == "p")
                {
                    return EmploymentType.PartTime;
                }
                _view.ShowError("Please type FullTime or PartTime.");
            }
        }

        private int AskWholeNumber(string label, int? current)
        {
            // int.TryParse never throws, so letters or symbols simply produce an error message.
            while (true)
            {
                string prompt = current == null ? $"{label}: " : $"{label} [{current}]: ";
                string input = _view.Prompt(prompt);

                if (input.Length == 0 && current != null)
                {
                    return current.Value;
                }
                if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                {
                    return value;
                }
                _view.ShowError($"{label} must be a whole number.");
            }
        }

        /// Asks which role. Returns null when the user cancels with 0.
        private PersonRole? AskRole(string question)
        {
            // Shows the numbered options and loops until a valid number (or 0 to cancel) is entered.
            _view.ShowMessage(question);
            _view.ShowMessage("  1. Performer");
            _view.ShowMessage("  2. Crew");
            _view.ShowMessage("  3. Vendor");
            _view.ShowMessage("  0. Cancel");

            while (true)
            {
                switch (_view.Prompt("Choice (0-3): "))
                {
                    case "1": return PersonRole.Performer;
                    case "2": return PersonRole.Crew;
                    case "3": return PersonRole.Vendor;
                    case "0": return null;
                    default: _view.ShowError("Please enter 1, 2, 3 or 0."); break;
                }
            }
        }

        /// Asks for a PersonID. Returns null when the user leaves it blank to cancel.</summary>
        private int? AskPersonId(string prompt)
        {
            // An empty answer cancels. Anything else must be a positive whole number, otherwise the
            // user is asked again (so a typo can never reach the database layer).
            while (true)
            {
                string input = _view.Prompt(prompt);
                if (input.Length == 0)
                {
                    return null;
                }
                if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && id > 0)
                {
                    return id;
                }
                _view.ShowError("A PersonID is a positive whole number.");
            }
        }

        private static bool TryParseDecimal(string text, out decimal value)
        {
            return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
        }

        /// Splits "Rock, Jazz ,, Pop" into a clean list of non empty, trimmed items.
        private static List<string> SplitList(string text)
        {
            // Split on commas, trim each item and drop blanks, so "Rock, ,Jazz" becomes [Rock, Jazz].
            return text.Split(',')
                       .Select(item => item.Trim())
                       .Where(item => item.Length > 0)
                       .ToList();
        }
    }
}
