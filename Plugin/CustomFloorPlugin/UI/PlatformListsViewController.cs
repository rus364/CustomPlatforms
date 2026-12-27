using System;
using System.Collections.Specialized;

using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.ViewControllers;

using CustomFloorPlugin.Configuration;
using CustomFloorPlugin.Models;
using CustomFloorPlugin.PlatformManagement;
using HMUI;
using Zenject;

namespace CustomFloorPlugin.UI;

[HotReload(RelativePathToLayout = "./PlatformLists.bsml")]
[ViewDefinition("CustomFloorPlugin.UI.PlatformLists.bsml")]
internal class PlatformListsViewController : BSMLAutomaticViewController
{
    [Inject] private readonly PluginConfig _config = null!;
    [Inject] private readonly AssetLoader _assetLoader = null!;
    [Inject] private readonly PlatformManager _platformManager = null!;
    [Inject] private readonly IPlatformSpawner _platformSpawner = null!;
    [Inject] private readonly EnvironmentsListModel _environments = null!;
    private EnvironmentInfoSO[] _stages = Array.Empty<EnvironmentInfoSO>();
    private int _previewRequest;

    [UIComponent("singleplayer-platforms-list")] private readonly CustomListTableData _singleplayerList = null!;
    [UIComponent("multiplayer-platforms-list")] private readonly CustomListTableData _multiplayerList = null!;
    [UIComponent("a360-platforms-list")] private readonly CustomListTableData _circleList = null!;
    [UIComponent("menu-platforms-list")] private readonly CustomListTableData _menuList = null!;

    private CustomListTableData[] _listTables = null!;
    private int _tabIndex;
    
    [UIAction("#post-parse")]
    public void PostParse()
    {
        _listTables = [_singleplayerList, _multiplayerList, _circleList, _menuList];
        for (int i = 0; i < _platformManager.AllPlatforms.Count; i++)
            AddCellForPlatform(_platformManager.AllPlatforms[i], i);
        _stages = PlatformManager.Stages(_environments);
        var solo = _singleplayerList.Data;
        solo[0] = new CustomListTableData.CustomCellInfo("Song Environment", "Use the map or game settings", _assetLoader.DefaultPlatformCover);
        solo[1] = new CustomListTableData.CustomCellInfo("Random Custom", "Installed .plat files", _assetLoader.RandomPlatformCover);
        solo.Insert(2, new CustomListTableData.CustomCellInfo("Random Built-in", "Beat Saber environments", _assetLoader.RandomPlatformCover));
        solo.Insert(3, new CustomListTableData.CustomCellInfo("Random All", "Built-in + custom platforms", _assetLoader.RandomPlatformCover));
        foreach (var stage in _stages)
            solo.Add(new CustomListTableData.CustomCellInfo(stage.environmentName, "Beat Saber  /  in song", _assetLoader.DefaultPlatformCover));
        for (int i = 0; i < _listTables.Length; i++)
        {
            int index = GetPlatformIndexForTabIndex(i);
            _listTables[i].TableView.ReloadData();
            _listTables[i].TableView.ScrollToCellWithIdx(index, TableView.ScrollPositionType.Beginning, false);
            _listTables[i].TableView.SelectCellWithIdx(index);
        }
    }

    public bool Enabled
    {
        get => _config.Enabled;
        set
        {
            _config.Enabled = value;
            OnDidSelectPlatform(null!, GetPlatformIndexForTabIndex(_tabIndex));
        }
    }

    public bool CustomSongPlatforms
    {
        get => _config.CustomSongPlatforms;
        set => _config.CustomSongPlatforms = value;
    }

    public bool OverrideIncompatibleRequirements
    {
        get => _config.OverrideIncompatibleRequirements;
        set => _config.OverrideIncompatibleRequirements = value;
    }
    
    [UIAction("select-tab")]
    public void OnDidSelectTab(SegmentedControl segmentedControl, int _)
    {
        _tabIndex = segmentedControl.selectedCellNumber;
        int index = GetPlatformIndexForTabIndex(_tabIndex);
        _listTables[segmentedControl.selectedCellNumber].TableView.ScrollToCellWithIdx(index, TableView.ScrollPositionType.Beginning, false);
        _listTables[segmentedControl.selectedCellNumber].TableView.SelectCellWithIdx(index, true);
    }

    [UIAction("select-platform")]
    public async void OnDidSelectPlatform(TableView _, int index)
    {
        int tab = _tabIndex;
        int request = ++_previewRequest;
        if (index < 0) return;
        if (tab == 0 && index >= 2)
        {
            int stage = index - _platformManager.AllPlatforms.Count - 2;
            if (index < 4 || stage >= 0)
            {
                if (stage >= _stages.Length) return;
                _config.SingleplayerPlatformHash = index == 2 ? PlatformManager.RandomBuiltIn :
                    index == 3 ? PlatformManager.RandomAll : PlatformManager.StagePrefix + _stages[stage].serializedName;
                _platformManager.SingleplayerPlatform = _platformManager.DefaultPlatform;
                await _platformSpawner.SpawnPlatform(_platformManager.DefaultPlatform);
                return;
            }
            index -= 2;
        }
        if (index >= _platformManager.AllPlatforms.Count) return;
        var platform = _platformManager.AllPlatforms[index];
        string hash = platform.platHash;
        await _platformSpawner.SpawnPlatform(platform);
        if (request != _previewRequest) return;
        foreach (var loaded in _platformManager.AllPlatforms)
            if (loaded.platHash == hash) { SetPlatformForTabIndex(tab, loaded); break; }
    }

    protected override async void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
    {
        base.DidActivate(firstActivation, addedToHierarchy, screenSystemEnabling);
        _platformManager.AllPlatforms.CollectionChanged -= OnCollectionDidChange;
        _platformManager.AllPlatforms.CollectionChanged += OnCollectionDidChange;
        RefreshListViews();
        await _platformSpawner.SpawnPlatform(GetPlatformForTabIndex(_tabIndex));
    }

    protected override async void DidDeactivate(bool removedFromHierarchy, bool screenSystemDisabling)
    {
        base.DidDeactivate(removedFromHierarchy, screenSystemDisabling);
        int index = GetPlatformIndexForTabIndex(_tabIndex);
        _listTables[_tabIndex].TableView.SelectCellWithIdx(index);
        await _platformSpawner.SpawnPlatform(_platformManager.MenuPlatform);
    }

    private void OnCollectionDidChange(object sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
        {
            foreach (CustomPlatform platform in e.NewItems)
                AddCellForPlatform(platform, e.NewStartingIndex, true);
            RefreshListViews();
        }
        else if (e.Action == NotifyCollectionChangedAction.Remove)
        {
            foreach (CustomPlatform platform in e.OldItems)
                RemoveCellForPlatform(platform, e.OldStartingIndex);
            RefreshListViews();
        }
    }

    private void RefreshListViews()
    {
        foreach (CustomListTableData t in _listTables)
            t.TableView.ReloadDataKeepingPosition();
    }

    private void AddCellForPlatform(CustomPlatform platform, int index, bool live = false)
    {
        CustomListTableData.CustomCellInfo cell = new(platform.platName, platform.platAuthor, platform.icon ? platform.icon : _assetLoader.FallbackCover);
        foreach (CustomListTableData listTable in _listTables)
            listTable.Data.Insert(index + (live && listTable == _singleplayerList ? 2 : 0), cell);
    }

    private void RemoveCellForPlatform(CustomPlatform platform, int index)
    {
        foreach (CustomListTableData listTable in _listTables)
        {
            listTable.Data.RemoveAt(index + (listTable == _singleplayerList ? 2 : 0));
            if (platform != GetPlatformForTabIndex(_tabIndex))
                continue;
            listTable.TableView.SelectCellWithIdx(0);
            listTable.TableView.ScrollToCellWithIdx(0, TableView.ScrollPositionType.Beginning, false);
        }
    }

    private int GetPlatformIndexForTabIndex(int tabIndex)
    {
        int index = Math.Max(0, _platformManager.AllPlatforms.IndexOf(GetPlatformForTabIndex(tabIndex)));
        if (tabIndex != 0) return index;
        string? choice = _config.SingleplayerPlatformHash;
        if (choice == PlatformManager.RandomBuiltIn) return 2;
        if (choice == PlatformManager.RandomAll) return 3;
        int stage = Array.FindIndex(_stages, e => PlatformManager.StagePrefix + e.serializedName == choice);
        if (stage >= 0) return _platformManager.AllPlatforms.Count + 2 + stage;
        return index >= 2 ? index + 2 : index;
    }

    private CustomPlatform GetPlatformForTabIndex(int tabIndex) => tabIndex switch
    {
        0 => _platformManager.SingleplayerPlatform,
        1 => _platformManager.MultiplayerPlatform,
        2 => _platformManager.A360Platform,
        3 => _platformManager.MenuPlatform,
        _ => _platformManager.DefaultPlatform
    };

    private void SetPlatformForTabIndex(int tabIndex, CustomPlatform platform)
    {
        switch (tabIndex)
        {
            case 0:
                _platformManager.SingleplayerPlatform = platform;
                _config.SingleplayerPlatformHash = platform.platHash;
                break;
            case 1:
                _platformManager.MultiplayerPlatform = platform;
                _config.MultiplayerPlatformHash = platform.platHash;
                break;
            case 2:
                _platformManager.A360Platform = platform;
                _config.A360PlatformHash = platform.platHash;
                break;
            case 3:
                _platformManager.MenuPlatform = platform;
                _config.MenuPlatformHash = platform.platHash;
                break;
        }
    }
}
