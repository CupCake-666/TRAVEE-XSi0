using System.Diagnostics;
using System.IO;
using UnityEditor;

namespace Travee.TicTacToe.Editor
{
    /// <summary>
    /// Opreste serverul adb (Android) cand se inchide editorul.
    ///
    /// De ce: cand proiectul are ca tinta Android, Unity porneste adb.exe, care ramane deschis si dupa ce
    /// inchizi Unity. adb mosteneste de la editor un fisier pe care biblioteca Meta (OVRPlugin) il tine
    /// deschis (%TEMP%\cache\TRiMSchema.json). La urmatoarea pornire, OVRPlugin incearca sa stearga fisierul,
    /// nu poate (e tinut de adb) si editorul se inchide brusc, imediat dupa linia
    /// „Telemetry_Init: calling startSession” din Editor.log.
    ///
    /// Daca totusi se intampla (de exemplu dupa o cadere), solutia manuala e:
    ///   &lt;folderul Unity&gt;\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe kill-server
    /// </summary>
    [InitializeOnLoad]
    static class AdbCleanupOnQuit
    {
        const string StartupKey = "Travee.AdbCleanupOnStartup";

        static readonly string AdbPath;
        static bool _done;

        static AdbCleanupOnQuit()
        {
            // Calea se afla acum: la iesirea procesului API-ul Unity nu mai e sigur de folosit.
            AdbPath = Path.Combine(EditorApplication.applicationContentsPath,
                "PlaybackEngines", "AndroidPlayer", "SDK", "platform-tools",
                Path.DirectorySeparatorChar == '\\' ? "adb.exe" : "adb");

            // O data pe sesiune, la pornire: opreste un adb ramas de la o sesiune anterioara (nu ajuta daca
            // biblioteca Meta s-a incarcat deja, dar nici nu strica; Unity porneste adb din nou cand ii trebuie).
            if (!SessionState.GetBool(StartupKey, false))
            {
                SessionState.SetBool(StartupKey, true);
                RunKillServer();
            }

            EditorApplication.quitting -= KillAdbServer;
            EditorApplication.quitting += KillAdbServer;
            // Iesirile din linia de comanda (ex. -runTests) nu trec prin „quitting”.
            System.AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
            System.AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
        }

        static void OnProcessExit(object sender, System.EventArgs e) => KillAdbServer();

        static void KillAdbServer()
        {
            if (_done) return;
            _done = true;
            RunKillServer();
        }

        static void RunKillServer()
        {
            string adb = AdbPath;
            if (string.IsNullOrEmpty(adb) || !File.Exists(adb)) return;
            try
            {
                using var process = Process.Start(new ProcessStartInfo(adb, "kill-server")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                process?.WaitForExit(3000);
            }
            catch
            {
                // Nu e critic: in cel mai rau caz adb ramane pornit, ca inainte.
            }
        }
    }
}
