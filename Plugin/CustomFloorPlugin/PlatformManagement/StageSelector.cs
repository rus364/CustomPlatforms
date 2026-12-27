using System;
using System.Linq;
using CustomFloorPlugin.Helpers;
using HarmonyLib;

namespace CustomFloorPlugin.PlatformManagement;

public sealed partial class PlatformManager
{
    // Keep built-in choices out of the descriptor cache and all multiplayer/menu lists.
    internal const string StagePrefix = "stage:";
    internal const string RandomBuiltIn = StagePrefix + "random";
    internal const string RandomAll = StagePrefix + "mixed";
    private readonly Harmony _stagePatch = new("CustomPlatforms.SoloStage.147");
    private static PlatformManager? _instance;
    private BeatmapKey? _customDraw;

    internal static EnvironmentInfoSO[] Stages(EnvironmentsListModel model) =>
        model.environmentInfos.Where(e => e != null && !e.isInDevelopment &&
            e.environmentType == EnvironmentType.Normal && !string.IsNullOrEmpty(e.serializedName))
            .OrderBy(e => e.environmentName, StringComparer.OrdinalIgnoreCase).ToArray();

    private void InstallStageSelector()
    {
        _instance = this;
        try
        {
            _stagePatch.Patch(AccessTools.Method(typeof(MenuTransitionsHelper), "StartStandardLevel"),
                prefix: new HarmonyMethod(typeof(PlatformManager), nameof(BeforeSolo)));
        }
        catch (Exception ex)
        {
            _siraLog.Warn($"Built-in stage selection unavailable: {ex.Message}");
        }
    }

    private void UninstallStageSelector()
    {
        if (_instance != this) return;
        _instance = null;
        _stagePatch.UnpatchSelf();
    }

    internal CustomPlatform ForCurrentLevel(BeatmapKey key) =>
        _customDraw.HasValue && _customDraw.Value.Equals(key) ? RandomPlatform : SingleplayerPlatform;

    private static void BeforeSolo(GameMode gameMode, ref BeatmapKey beatmapKey,
        EnvironmentsListModel environmentsListModel, ref OverrideEnvironmentSettings overrideEnvironmentSettings)
    {
        var manager = _instance;
        if (manager == null) return;
        manager._customDraw = null;
        var choice = manager._config.SingleplayerPlatformHash;
        if (!manager._config.Enabled || choice == null || !choice.StartsWith(StagePrefix, StringComparison.Ordinal)
            || (gameMode != GameMode.Solo && gameMode != GameMode.Practice)
            || beatmapKey.characteristic.ContainsRotationEvents() || environmentsListModel == null) return;

        try
        {
            if (manager.APIRequestedPlatform != null ||
                (!manager._config.OverrideIncompatibleRequirements &&
                 beatmapKey.RequiresAny("Chroma", "Noodle Extensions", "Vivify", "Cinema"))) return;

            var stages = Stages(environmentsListModel);
            if (stages.Length == 0) return;
            EnvironmentInfoSO? selected;
            if (choice == RandomBuiltIn || choice == RandomAll)
            {
                int custom = choice == RandomAll ? manager.AllPlatforms.Count - BuildInPlatformsCount : 0;
                int index = manager._random.Next(stages.Length + Math.Max(custom, 0));
                if (index >= stages.Length)
                {
                    manager._customDraw = beatmapKey;
                    manager._siraLog.Debug("Solo stage: random custom platform");
                    return;
                }
                selected = stages[index];
            }
            else selected = stages.FirstOrDefault(e => StagePrefix + e.serializedName == choice);
            if (selected == null) return;

            // This instance belongs to this transition only. Never mutate the player's settings.
            var settings = new OverrideEnvironmentSettings { overrideEnvironments = true };
            settings.SetEnvironmentInfoForType(EnvironmentType.Normal, selected);
            overrideEnvironmentSettings = settings;
            manager._siraLog.Debug($"Solo stage: {choice} -> {selected.serializedName}");
        }
        catch (Exception ex)
        {
            manager._siraLog.Warn($"Using original song environment: {ex.Message}");
        }
    }
}
