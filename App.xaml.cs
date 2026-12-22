using Microsoft.UI.Xaml;
using System.Security.Principal;

namespace VanaportalPatcher;

public partial class App : Application
{
    private Window? _window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var commandLine = Environment.GetCommandLineArgs();
        if (commandLine.Length >= 4 && commandLine[1] == "--elevated-install")
        {
            var logPath = Path.Combine(Path.GetTempPath(), "VanaportalPatcher-install.log");
            try
            {
                if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)) Environment.Exit(5);
                var archive = Path.GetFullPath(commandLine[2]);
                var gamePathArgument = commandLine[3].Trim().Trim('"');
                if (gamePathArgument.EndsWith('"')) throw new InvalidDataException("The installation path argument is malformed.");
                var gamePath = Path.GetFullPath(gamePathArgument);
                if (!File.Exists(archive)) throw new FileNotFoundException("The downloaded update archive was not found.", archive);
                if (!Directory.Exists(gamePath)) throw new DirectoryNotFoundException($"The existing FFXI installation directory was not found: {gamePath}");
                var stage = Path.Combine(Path.GetTempPath(), "VanaportalPatcher", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(stage);
                try
                {
                    System.IO.Compression.ZipFile.ExtractToDirectory(archive, stage, true);
                    var root = stage;
                    var dirs = Directory.GetDirectories(stage);
                    if (!Directory.Exists(Path.Combine(root, "ROM")) && dirs.Length == 1) root = dirs[0];
                    foreach (var sourceDirectory in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
                    {
                        var relativeDirectory = Path.GetRelativePath(root, sourceDirectory);
                        Directory.CreateDirectory(Path.Combine(gamePath, relativeDirectory));
                    }
                    foreach (var sourceFile in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                        File.Copy(sourceFile, Path.Combine(gamePath, Path.GetRelativePath(root, sourceFile)), true);
                }
                finally { try { Directory.Delete(stage, true); } catch { } }
                File.WriteAllText(logPath, "SUCCESS");
                Environment.Exit(0);
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(logPath, $"{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}"); } catch { }
                Environment.Exit(1);
            }
            return;
        }
        _window = new MainWindow();
        _window.Activate();
    }
}
