#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using FestivalOps.Models;
using FestivalOps.Services;

namespace FestivalOps.Views
{
    
    /// The View in MVC: it ONLY prints text and reads text. It contains no SQL,
    /// no business rules and no calls to the service or the database.
    /// Everything it displays is handed to it by the controller.
    
    public class ConsoleView : IFestivalView
    {
        // ---------------------------------------------------------------------
        // Everything that touches System.Console lives in this class and nowhere else. That is what
        // "the View contains console input/output only" means: if the application later got a
        // different interface (a window, a web page) only this class would need replacing.
        public void ShowBanner()
        {
            // The title box uses Unicode box-drawing characters (Program.cs switches the console to UTF-8).
            Console.WriteLine("╔═══════════════════════════════════════════╗");
            Console.WriteLine("║     FESTIVAL OPERATIONS MANAGEMENT        ║");
            Console.WriteLine("╚═══════════════════════════════════════════╝");
        }


        public void ShowMenu()
        {
            // Prints the numbered options. Choices 6 and 7 are the optional extension features.
            Console.WriteLine();
            Console.WriteLine("=== MAIN MENU ===");
            Console.WriteLine("1. Add a new record");
            Console.WriteLine("2. View all records");
            Console.WriteLine("3. View records by role");
            Console.WriteLine("4. Edit a record");
            Console.WriteLine("5. Delete a record");
            Console.WriteLine("6. Search by name or email");
            Console.WriteLine("7. Cost estimate report");
            Console.WriteLine("0. Exit");
        }

        /// <inheritdoc />
        public string Prompt(string text)
        {
            // Console.Write (not WriteLine) keeps the cursor on the same line as the question.
            Console.Write(text);
            string? line = Console.ReadLine();

            // ReadLine returns null when the input stream is closed (Ctrl+D or piped
            // input ending). Signal that so the controller can exit instead of looping forever.
            if (line == null)
            {
                throw new EndOfStreamException("The input stream was closed.");
            }
            return line.Trim();
        }

        /// <inheritdoc />
        public bool Confirm(string question)
        {
            // Anything other than y/yes/n/no is rejected, so only a deliberate answer can confirm a delete.
            while (true)
            {
                string answer = Prompt(question).ToLowerInvariant();
                if (answer == "y" || answer == "yes")
                {
                    return true;
                }
                if (answer == "n" || answer == "no")
                {
                    return false;
                }
                ShowError("Please answer y or n.");
            }
        }

        /// <inheritdoc />
        public void ShowMessage(string text)
        {
            Console.WriteLine(text);
        }

        /// <inheritdoc />
        public void ShowSuccess(string text)
        {
            // The tick prefix makes successes easy to tell apart from errors.
            Console.WriteLine("✓ " + text);
        }

        /// <inheritdoc />
        public void ShowError(string text)
        {
            // The warning prefix marks messages that need the user's attention.
            Console.WriteLine("⚠ " + text);
        }

        /// <inheritdoc />
        public void ShowPerson(Person person)
        {
            // ToDisplayLines() builds the text inside the model; the view only decides how to print it.
            Console.WriteLine();
            foreach (string line in person.ToDisplayLines())
            {
                Console.WriteLine(line);
            }
            Console.WriteLine();
        }

        /// <inheritdoc />
        public void ShowPeople(string title, IReadOnlyList<Person> people)
        {
            // Takes a list of the abstract type Person, so one method displays performers, crew and
            // vendors alike.
            Console.WriteLine();
            Console.WriteLine("=== " + title + " ===");

            if (people.Count == 0)
            {
                Console.WriteLine("No records found.");
                return;
            }

            Console.WriteLine("Total records: " + people.Count);
            for (int i = 0; i < people.Count; i++)
            {
                Console.WriteLine();
                Console.WriteLine("--- Record " + (i + 1) + " of " + people.Count + " ---");

                // Polymorphism: each Person subclass supplies its own role specific lines.
                foreach (string line in people[i].ToDisplayLines())
                {
                    Console.WriteLine(line);
                }
            }
        }

        /// <inheritdoc />
        public void ShowCostSummary(IReadOnlyList<CostSummaryLine> lines)
        {
            Console.WriteLine();
            Console.WriteLine("=== COST ESTIMATE REPORT ===");
            Console.WriteLine("Role".PadRight(12) + "Records".PadRight(10) + "Estimated cost");

            // Money is decimal throughout the program (never float or double) so totals are exact.
            decimal grandTotal = 0m;
            foreach (CostSummaryLine line in lines)
            {
                Console.WriteLine(
                    line.Role.ToString().PadRight(12) +
                    line.Count.ToString(CultureInfo.InvariantCulture).PadRight(10) +
                    "£" + line.TotalCost.ToString("N2", CultureInfo.InvariantCulture));
                grandTotal += line.TotalCost;
            }

            // A divider line, then the grand total of all roles.
            Console.WriteLine(new string('-', 40));
            Console.WriteLine("TOTAL".PadRight(22) + "£" + grandTotal.ToString("N2", CultureInfo.InvariantCulture));
            Console.WriteLine("(Performers: fee. Crew: hourly rate x weekly hours. Vendors: no direct cost.)");
        }
    }
}
