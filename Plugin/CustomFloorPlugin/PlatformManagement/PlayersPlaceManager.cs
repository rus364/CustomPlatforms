using System;
using System.Threading.Tasks;
using IPA.Utilities.Async;
using SiraUtil.Logging;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CustomFloorPlugin.PlatformManagement;

/// <summary>
/// Handles the use of the placeholder PlayersPlace used when showing CustomPlatforms in the menu
/// </summary>
internal class PlayersPlaceManager
{
    private readonly SiraLog logger;
    
    // PlayersPlace is created lazily and asynchronously
    private GameObject? playersPlace;
    private bool isActive;
    private bool isLoading;

    public PlayersPlaceManager(SiraLog logger)
    {
        this.logger = logger;
    }

    public void SetActive(bool active)
    {
        isActive = active;
        if (isLoading) return;
        if (playersPlace == null)
        {
            if (!active) return;
            UnityMainThreadTaskScheduler.Factory.StartNew(CreatePlayersPlace);
        }
        else
        {
            playersPlace.SetActive(active);
        }
    }

    private async Task CreatePlayersPlace()
    {
        if (isLoading || playersPlace != null) return;
        SceneInstance? sceneInstance = null;
        try
        {
            isLoading = true;
            SceneManager.sceneLoaded += HideTemplate;
            sceneInstance = await Addressables.LoadSceneAsync("DefaultEnvironment", LoadSceneMode.Additive).Task;
            var sceneObjects = sceneInstance.Value.Scene.GetRootGameObjects();
            var env = sceneObjects[0];
            var template = env.transform.Find("PlayersPlace").gameObject;
            playersPlace = Object.Instantiate(template);
            playersPlace.name = "CustomPlatformsPlayersPlace";
            // The decorative clone does not have the gameplay settings or random seed bindings.
            foreach (var behaviour in playersPlace.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour && behaviour.GetType().Name is "GraphicSettingsConditionalActivator" or "SetParticleSystemSeed")
                    behaviour.enabled = false;
            var mirror = playersPlace.GetComponentInChildren<Mirror>();
            mirror._reflectionPlaneTransform = mirror.transform;
            isLoading = false;
            SetActive(isActive);
        }
        catch (Exception ex)
        {
            logger.Critical(ex);
        }
        finally
        {
            SceneManager.sceneLoaded -= HideTemplate;
            isLoading = false;
            if (sceneInstance.HasValue)
            {
                Addressables.UnloadSceneAsync(sceneInstance.Value);
            }
        }
    }

    // Only the template is needed here. The temporary scene has no gameplay DI context.
    private static void HideTemplate(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Additive || scene.name != "DefaultEnvironment" ||
            SceneManager.GetActiveScene().name != "MainMenu") return;
        foreach (var root in scene.GetRootGameObjects()) root.SetActive(false);
    }
}
