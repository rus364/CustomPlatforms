using System;
using System.Threading.Tasks;
using CustomFloorPlugin.Configuration;
using CustomFloorPlugin.Helpers;
using CustomFloorPlugin.Models;
using Zenject;

namespace CustomFloorPlugin.PlatformManagement;

public sealed class StandardGameplayPlatformSpawner : IPlatformSpawner, IInitializable, IDisposable
{
    private readonly PlatformManager _platformManager;
    private readonly DiContainer _container;
    private readonly IEnvironmentHider _environmentHider;
    private readonly StandardLevelScenesTransitionSetupData _scenesTransitionSetupData;
    private readonly PluginConfig _config;

    public StandardGameplayPlatformSpawner(
        PlatformManager platformManager,
        DiContainer container,
        IEnvironmentHider environmentHider,
        StandardLevelScenesTransitionSetupData scenesTransitionSetupData,
        PluginConfig config)
    {
        _platformManager = platformManager;
        _container = container;
        _environmentHider = environmentHider;
        _scenesTransitionSetupData = scenesTransitionSetupData;
        _config = config;
    }

    public async void Initialize()
    {
        _platformManager.RestoreMenuOnReturn = true;
        if (_platformManager.APIRequestedPlatform != null)
        {
            await SpawnPlatform(_platformManager.APIRequestedPlatform);
            return;
        }
        
        if (!_config.OverrideIncompatibleRequirements)
        {
            var hasIncompatibleRequirement = _scenesTransitionSetupData.beatmapKey.RequiresAny(
                "Noodle Extensions", "Vivify", "Cinema");

            if (hasIncompatibleRequirement)
            {
                // A random menu selection is a descriptor, not the visible object.
                // Return to the native stage and cancel a pending preview as well.
                await _platformManager.SpawnPlatform(_platformManager.DefaultPlatform, _container);
                return;
            }
        }
        
        var currentPlatform = _scenesTransitionSetupData.HasRotationEvents() ? _platformManager.A360Platform
            : _platformManager.ForCurrentLevel(_scenesTransitionSetupData.beatmapKey);
        
        await SpawnPlatform(currentPlatform);
    }

    public void Dispose()
    {
        // The menu container takes over after gameplay-scoped Chroma patches are removed.
        _platformManager.ActivePlatform.Disable();
    }

    public async Task SpawnPlatform(CustomPlatform customPlatform)
    {
        var spawnedPlatform = await _platformManager.SpawnPlatform(customPlatform, _container);
        if (spawnedPlatform == _platformManager.DefaultPlatform) return;
        await _environmentHider.HideObjectsForPlatform(spawnedPlatform);
    }
}
