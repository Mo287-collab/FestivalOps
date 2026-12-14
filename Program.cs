#nullable enable
using System;
using System.Text;
using FestivalOps.Controllers;
using FestivalOps.Data;
using FestivalOps.Services;
using FestivalOps.Views;

namespace FestivalOps
{
    /// The composition root: the one place that knows about every concrete class.
    /// It builds the layers from the bottom up and hands each layer the interface
    /// of the layer below (constructor injection), then starts the controller.
    internal static class Program
    {
        private static void Main()
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch (Exception)
            {
                // Some hosts do not allow changing the encoding; the program still works.
            }

            // Data Access layer
            IPersonRepository repository = new MySqlPersonRepository(DbConfig.ConnectionString);

            // Business layer
            IPersonService service = new PersonService(repository);

            // View (console input/output only)
            IFestivalView view = new ConsoleView();

            // Controller (menu logic)
            MenuController controller = new MenuController(service, view);
            controller.Run();
        }
    }
}
