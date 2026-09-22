using System.Linq;
using System.Windows;
using MemoryManager.Views;

namespace MemoryManager
{
    public partial class App : Application
    {
        private void Application_Startup(object sender, StartupEventArgs e)
        {
            bool silent = e.Args.Contains("--silent");
            var mainWindow = new MainWindow(silent);
            if (!silent)
            {
                mainWindow.Show();
            }
        }
    }
}
