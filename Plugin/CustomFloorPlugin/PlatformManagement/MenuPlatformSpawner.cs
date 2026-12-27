using System.Threading.Tasks;
using System;
using UnityEngine.SceneManagement;
using CustomFloorPlugin.Models;
using Zenject;

namespace CustomFloorPlugin.PlatformManagement;

public sealed class MenuPlatformSpawner : IPlatformSpawner, IInitializable, IDisposable
{
    private readonly PlatformManager _platformManager;
    private readonly DiContainer _container;
    private readonly IEnvironmentHider _environmentHider;

    public MenuPlatformSpawner(
        PlatformManager platformManager,
        DiContainer container,
        IEnvironmentHider environmentHider)
    {
        _platformManager = platformManager;
        _container = container;
        _environmentHider = environmentHider;
    }

    public async void Initialize()
    {
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        _platformManager.RestoreMenuOnReturn = false;
        await SpawnPlatform(_platformManager.MenuPlatform);
    }

    public void Dispose() => SceneManager.activeSceneChanged -= OnActiveSceneChanged;

    private async void OnActiveSceneChanged(Scene previous, Scene current)
    {
        if (current.name != "MainMenu" || !_platformManager.RestoreMenuOnReturn) return;
        _platformManager.RestoreMenuOnReturn = false;
        do { await Task.Yield(); }
        while (SceneManager.GetSceneByName("GameCore").isLoaded && current == SceneManager.GetActiveScene());
        if (current == SceneManager.GetActiveScene()) await SpawnPlatform(_platformManager.MenuPlatform);
    }

    public async Task SpawnPlatform(CustomPlatform platform)
    {
        var spawnedPlatform = await _platformManager.SpawnPlatform(platform, _container);
        await _environmentHider.HideObjectsForPlatform(spawnedPlatform);
    }
}
