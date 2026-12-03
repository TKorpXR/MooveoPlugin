using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// En build, relie les réglages <see cref="MooveoGameSettings"/> du jeu à Mooveo (cf.
/// <see cref="MooveoSettingsStore"/>). Sans classe de ce genre, rien n'est créé.
/// </summary>
public class MooveoSettingsSync : MonoBehaviour
{
    private const float Interval = 1f;
    private MooveoSettingsStore _store;
    private float _next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        // L'éditeur ne touche pas aux fichiers du poste ; le lancement des vérifications n'applique rien.
        if (Application.isEditor || Application.isBatchMode || MooveoCheckExport.Active) return;
        List<MooveoGameSetting> settings = MooveoGameSettings.Collect();
        if (settings.Count == 0) return;

        var host = new GameObject(nameof(MooveoSettingsSync)) { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(host);
        host.AddComponent<MooveoSettingsSync>()._store = new MooveoSettingsStore(
            Path.Combine(GlobalSettings.Core.GlobalSettings.GetAppRootPath(), MooveoSettingsSchema.ValuesFileName), settings);
    }

    // Start et non Awake : les objets de la première scène sont prêts.
    private void Start() => _store.ApplyPending();

    private void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Interval;
        _store.Mirror();
    }

    private void OnApplicationQuit() => _store.Mirror();
}
