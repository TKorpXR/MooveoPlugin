using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Un jeu passé sous Mooveo (il porte un <see cref="MooveoGameRequirements"/>) ne démarre que depuis
/// l'application Mooveo : sans elle, personne n'a vérifié le matériel ni calibré l'écran.
///
/// Refus AVANT le chargement de SteamVR et de la première scène : un message Windows, puis la sortie.
/// Jamais dans l'éditeur, ni dans un Development Build, qui gardent l'écran de calibration du SDK
/// pour le développement.
/// </summary>
public static class MooveoLaunchGuard
{
    private static bool _done;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void OnStartup() => EnsureLaunchedByMooveo();

    /// <summary>
    /// Sans effet si le jeu peut démarrer, sinon ferme le processus et ne rend pas la main. Appelable
    /// par tout code qui agit aussi tôt (<see cref="SteamVRBootstrap"/>) : l'ordre des méthodes d'une
    /// même phase n'est pas garanti.
    /// </summary>
    public static void EnsureLaunchedByMooveo()
    {
        if (_done) return;
        _done = true;

        if (Application.isEditor || Application.isBatchMode || MooveoCheckExport.Active || Debug.isDebugBuild) return;
        if (MooveoGameRequirements.Load() == null) return;
        if (MooveoSession.Active) return;

        string reason = MooveoSession.Error == null
            ? "Ce jeu se lance depuis l'application Mooveo.\n\nOuvrez Mooveo, puis cliquez sur « Jouer »."
            : "Mooveo n'a pas pu préparer ce jeu.\n\n" + MooveoSession.Error +
              "\n\nMettez à jour Mooveo et le jeu, puis relancez-le depuis Mooveo.";
        Debug.LogError("[MooveoLaunchGuard] Lancement refusé : " + reason.Replace('\n', ' '));

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        MessageBox(IntPtr.Zero, reason, Application.productName, MB_ICONINFORMATION | MB_SETFOREGROUND | MB_TOPMOST);
#endif
        // ⚠ Pas Application.Quit : il attend la fin de la première image, SteamVR aurait déjà démarré.
        System.Diagnostics.Process.GetCurrentProcess().Kill();
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private const uint MB_ICONINFORMATION = 0x40;
    private const uint MB_SETFOREGROUND = 0x10000;
    private const uint MB_TOPMOST = 0x40000;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
    private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);
#endif
}
