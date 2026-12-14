#nullable enable
using System.Collections.Generic;
using FestivalOps.Models;
using FestivalOps.Services;

namespace FestivalOps.Views
{
    
    /// The contract of the View in MVC. The controller depends on this interface,
    /// so the console view could be replaced (for example by a test view) without
    /// changing the controller. Every member is about input or output only: there
    /// are no business rules and no database calls here.
    
    public interface IFestivalView
    {
        /// Shows the application title.
        void ShowBanner();

        /// Shows the numbered main menu.
        void ShowMenu();

        /// hows a prompt and returns what the user typed.
        string Prompt(string text);

        /// Asks a yes/no question and keeps asking until the answer is y or n.
        /// The question to display.true for yes, false for no.
        bool Confirm(string question);

        /// Shows a neutral message (instructions, headings, cancellations).
        void ShowMessage(string text);

        /// Shows a message reporting that something worked.
        void ShowSuccess(string text);

        /// Shows a message reporting that something went wrong.
        void ShowError(string text);

        /// Shows the full details of one person.
        void ShowPerson(Person person);

        /// Shows a titled list of people (or "No records found").
        void ShowPeople(string title, IReadOnlyList<Person> people);

        /// Shows the cost-estimate report as a small table with a total.
        /// One line per role.
        void ShowCostSummary(IReadOnlyList<CostSummaryLine> lines);
    }
}
