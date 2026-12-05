using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ExileCore;
using ExileCore.PoEMemory;
using ExileCore.PoEMemory.Components;
using ExileCore.PoEMemory.Elements.InventoryElements;
using ExileCore.PoEMemory.MemoryObjects;
using ExileCore.Shared.Interfaces;
using ExileCore.Shared.Nodes;
using SharpDX;

namespace RitualAdvisor;

[ExileCore.Shared.Attributes.Submenu(CollapsedByDefault = false)]
public class SpecialModChecklistSettings
{
    // Base / Item Tag Toggles
    public ToggleNode FracturedItems { get; set; } = new ToggleNode(true);
    public ToggleNode SynthesisedItems { get; set; } = new ToggleNode(true);
    public ToggleNode CorruptedImplicits { get; set; } = new ToggleNode(true);

    // Jackpot Implicit Keyword Checkboxes
    public ToggleNode MaxPowerCharges { get; set; } = new ToggleNode(true);
    public ToggleNode MaxFrenzyCharges { get; set; } = new ToggleNode(true);
    public ToggleNode MaxEnduranceCharges { get; set; } = new ToggleNode(true);
    public ToggleNode AdditionalArrow { get; set; } = new ToggleNode(true);
    public ToggleNode EnemiesExplode { get; set; } = new ToggleNode(true);
    public ToggleNode OnslaughtOnHit { get; set; } = new ToggleNode(true);
    public ToggleNode ManaReservationEfficiency { get; set; } = new ToggleNode(true);
    public ToggleNode AdditionalProjectile { get; set; } = new ToggleNode(true);
    public ToggleNode LevelOfAllGems { get; set; } = new ToggleNode(true);
    public ToggleNode CurseEnemiesWith { get; set; } = new ToggleNode(true);
}

public class RitualAdvisorSettings : ISettings
{
    public ToggleNode Enable { get; set; } = new ToggleNode(true);
    public ToggleNode ShowAdviceWindow { get; set; } = new ToggleNode(true);
    public ToggleNode ShowHoverBreakdown { get; set; } = new ToggleNode(true);
    public ToggleNode HighlightSpecialMods { get; set; } = new ToggleNode(true);
    public ToggleNode EnableSoundAlerts { get; set; } = new ToggleNode(true);
    public ToggleNode PingOnSpecialMods { get; set; } = new ToggleNode(true);
    public ToggleNode AutoDetectLeague { get; set; } = new ToggleNode(true);
    public TextNode LeagueName { get; set; } = new TextNode("Standard");
    public ButtonNode RefreshPrices { get; set; } = new ButtonNode();
    public ButtonNode ReloadFilterFiles { get; set; } = new ButtonNode();
    public ButtonNode OpenWhitelistFile { get; set; } = new ButtonNode();
    public ButtonNode OpenBlacklistFile { get; set; } = new ButtonNode();
    public TextNode ItemWhitelist { get; set; } = new TextNode("");
    public TextNode ItemBlacklist { get; set; } = new TextNode("");
    public RangeNode<float> WhitelistChaosValue { get; set; } = new RangeNode<float>(50.0f, 1f, 500f);
    public RangeNode<float> MinChaosValue { get; set; } = new RangeNode<float>(2.0f, 0f, 100f);
    public RangeNode<float> MinDeferChaosValue { get; set; } = new RangeNode<float>(10.0f, 0f, 200f);
    public RangeNode<float> MinChaosPer1kTribute { get; set; } = new RangeNode<float>(1.5f, 0f, 50f);
    public RangeNode<float> MinRerollKeepValue { get; set; } = new RangeNode<float>(10.0f, 0f, 200f);
    public RangeNode<float> SoundAlertMinChaos { get; set; } = new RangeNode<float>(20.0f, 1f, 500f);
    public RangeNode<int> MinHighRollPercent { get; set; } = new RangeNode<int>(85, 50, 100);
    public SpecialModChecklistSettings SpecialModsChecklist { get; set; } = new SpecialModChecklistSettings();
}



public class ModEvaluationResult
{
    public bool HasSpecialTag => IsFractured || IsSynthesised || HasValuableCorruptedImplicit || IsJackpotImplicit;
    public bool IsFractured { get; set; }
    public bool IsSynthesised { get; set; }
    public bool HasValuableCorruptedImplicit { get; set; }
    public bool IsJackpotImplicit { get; set; }
    public double EstimatedModChaosValue { get; set; }
    public List<string> HighlightedMods { get; set; } = new();
    public string SummaryTag { get; set; } = string.Empty;
}


public interface IModValueProvider
{
    ModEvaluationResult EvaluateItemMods(Entity entity, SpecialModChecklistSettings checklist);
}

public class DefaultRitualModEvaluator : IModValueProvider
{
    private static readonly (string Keyword, Func<SpecialModChecklistSettings, bool> IsEnabled)[] JackpotRules =
    {
        ("Maximum Power Charges", s => s.MaxPowerCharges.Value),
        ("Maximum Frenzy Charges", s => s.MaxFrenzyCharges.Value),
        ("Maximum Endurance Charges", s => s.MaxEnduranceCharges.Value),
        ("additional Arrow", s => s.AdditionalArrow.Value),
        ("Enemies you Kill Explode", s => s.EnemiesExplode.Value),
        ("Onslaught on Hit", s => s.OnslaughtOnHit.Value),
        ("Mana Reservation Efficiency", s => s.ManaReservationEfficiency.Value),
        ("Skills fire an additional Projectile", s => s.AdditionalProjectile.Value),
        ("Level of all", s => s.LevelOfAllGems.Value),
        ("Curse Enemies with", s => s.CurseEnemiesWith.Value)
    };

    public ModEvaluationResult EvaluateItemMods(Entity entity, SpecialModChecklistSettings checklist)
    {
        var result = new ModEvaluationResult();
        if (entity == null || !entity.IsValid || checklist == null) return result;

        var mods = entity.GetComponent<Mods>();
        var baseComp = entity.GetComponent<Base>();
        if (mods == null) return result;

        // 1. Synthesised check (only if checked in settings)
        if (checklist.SynthesisedItems.Value && mods.Synthesised)
            result.IsSynthesised = true;

        // 2. Fractured check (only if checked in settings)
        var fracturedMods = mods.FracturedMods;
        if (fracturedMods != null && fracturedMods.Count > 0)
        {
            if (checklist.FracturedItems.Value)
                result.IsFractured = true;

            foreach (var fMod in fracturedMods)
            {
                if (checklist.FracturedItems.Value)
                {
                    string desc = FormatModSummary(fMod);
                    if (!string.IsNullOrEmpty(desc))
                        result.HighlightedMods.Add($"[Frac] {desc}");
                }

                result.EstimatedModChaosValue += LookupExternalModChaosValue(fMod);
            }
        }

        // 3. Implicits check (Synthesised, Corrupted, and checked Jackpot keywords)
        bool isCorrupted = baseComp?.isCorrupted ?? false;
        var implicitMods = mods.ImplicitMods;
        if (implicitMods != null && implicitMods.Count > 0)
        {
            foreach (var imp in implicitMods)
            {
                string desc = FormatModSummary(imp);
                if (string.IsNullOrEmpty(desc)) continue;

                bool isCheckedJackpot = JackpotRules.Any(rule =>
                    rule.IsEnabled(checklist) &&
                    desc.Contains(rule.Keyword, StringComparison.OrdinalIgnoreCase));

                bool matchSynth = result.IsSynthesised;
                bool matchCorr = isCorrupted && !mods.Synthesised && checklist.CorruptedImplicits.Value;

                if (matchSynth || matchCorr || isCheckedJackpot)
                {
                    if (matchCorr)
                        result.HasValuableCorruptedImplicit = true;

                    if (isCheckedJackpot)
                        result.IsJackpotImplicit = true;

                    string prefix = matchSynth ? "[Synth]" : (matchCorr ? "[Corr]" : "[Imp]");
                    result.HighlightedMods.Add($"{prefix} {desc}");
                }

                result.EstimatedModChaosValue += LookupExternalModChaosValue(imp);
            }
        }

        // 4. Skeleton hook for explicit rare mods from external plugin/table later
        if (mods.ItemMods != null)
        {
            foreach (var exp in mods.ItemMods)
            {
                result.EstimatedModChaosValue += LookupExternalModChaosValue(exp);
            }
        }

        if (result.IsJackpotImplicit)
            result.SummaryTag = "JACKPOT IMPLICIT";
        else if (result.IsSynthesised)
            result.SummaryTag = "SYNTH";
        else if (result.IsFractured)
            result.SummaryTag = "FRACTURED";
        else if (result.HasValuableCorruptedImplicit)
            result.SummaryTag = "CORR IMPLICIT";

        return result;
    }

    private double LookupExternalModChaosValue(ItemMod mod)
    {
        return 0.0;
    }

    private string FormatModSummary(ItemMod mod)
    {
        if (mod == null) return string.Empty;
        string display = mod.DisplayName;
        if (!string.IsNullOrWhiteSpace(display))
            return display;

        return mod.Name ?? string.Empty;
    }
}


public class ScoredRitualItem
{
    public NormalInventoryItem Slot { get; set; }
    public long EntityAddress { get; set; }
    public string Name { get; set; }
    public int StackSize { get; set; }
    public int TributeCost { get; set; }
    public double UnitChaosValue { get; set; }
    public double TotalChaosValue { get; set; }
    public int RollPerfection { get; set; } = -1;
    public ModEvaluationResult ModEval { get; set; } = new();
    public double ChaosPer1kTribute => TributeCost > 0 ? (TotalChaosValue / TributeCost) * 1000.0 : 0;
    public bool IsWhitelisted { get; set; }
    public bool IsBlacklisted { get; set; }
}

public class RitualAdvisor : BaseSettingsPlugin<RitualAdvisorSettings>
{
    private readonly Dictionary<string, double> _chaosPrices = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(long Address, string Name, int Stack), int> _cachedTributeCosts = new();
    private readonly List<string> _fileWhitelist = new();
    private readonly List<string> _fileBlacklist = new();
    private readonly IModValueProvider _modEvaluator = new DefaultRitualModEvaluator();

    private CancellationTokenSource _cts = new();
    private Action _onRefreshPressed;
    private Action _onReloadFilesPressed;
    private Action _onOpenWhitelistPressed;
    private Action _onOpenBlacklistPressed;
    private Task _activeFetchTask;

    private DateTime _lastPriceFetch = DateTime.MinValue;
    private string _fetchedLeague = string.Empty;
    private string _lastAlertShopSignature = string.Empty;
    private bool _isFetching = false;
    private double _divineChaosValue = 150.0;
    private int _cachedRerollCost = 2000;

    public override bool Initialise()
    {
        _onRefreshPressed = () => TrySyncLeagueAndFetch(forceRefresh: true);
        _onReloadFilesPressed = () =>
        {
            LoadCustomFilterFiles();
            LogMessage($"RitualAdvisor: Reloaded filter files ({_fileWhitelist.Count} whitelisted, {_fileBlacklist.Count} blacklisted).", 5);
        };
        _onOpenWhitelistPressed = () => OpenFilterFile("RitualWhitelist.txt");
        _onOpenBlacklistPressed = () => OpenFilterFile("RitualBlacklist.txt");

        Settings.RefreshPrices.OnPressed += _onRefreshPressed;
        Settings.ReloadFilterFiles.OnPressed += _onReloadFilesPressed;
        Settings.OpenWhitelistFile.OnPressed += _onOpenWhitelistPressed;
        Settings.OpenBlacklistFile.OnPressed += _onOpenBlacklistPressed;

        LoadCustomFilterFiles();
        TrySyncLeagueAndFetch();
        return true;
    }

    public override void AreaChange(AreaInstance area)
    {
        _cachedTributeCosts.Clear();
        _lastAlertShopSignature = string.Empty;
    }

    public override void OnUnload()
    {
        Cleanup();
        base.OnUnload();
    }

    public override void OnClose()
    {
        Cleanup();
        base.OnClose();
    }

    private void Cleanup()
    {
        if (_onRefreshPressed != null && Settings?.RefreshPrices != null)
        {
            Settings.RefreshPrices.OnPressed -= _onRefreshPressed;
            _onRefreshPressed = null;
        }

        if (_onReloadFilesPressed != null && Settings?.ReloadFilterFiles != null)
        {
            Settings.ReloadFilterFiles.OnPressed -= _onReloadFilesPressed;
            _onReloadFilesPressed = null;
        }

        if (_onOpenWhitelistPressed != null && Settings?.OpenWhitelistFile != null)
        {
            Settings.OpenWhitelistFile.OnPressed -= _onOpenWhitelistPressed;
            _onOpenWhitelistPressed = null;
        }

        if (_onOpenBlacklistPressed != null && Settings?.OpenBlacklistFile != null)
        {
            Settings.OpenBlacklistFile.OnPressed -= _onOpenBlacklistPressed;
            _onOpenBlacklistPressed = null;
        }

        try
        {
            _cts?.Cancel();
            _activeFetchTask?.Wait(500);
            _cts?.Dispose();
            _cts = null;
            _activeFetchTask = null;
        }
        catch { }

        _chaosPrices.Clear();
        _cachedTributeCosts.Clear();
        _fileWhitelist.Clear();
        _fileBlacklist.Clear();
        _lastAlertShopSignature = string.Empty;

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }


    private void LoadCustomFilterFiles()
    {
        if (string.IsNullOrEmpty(DirectoryFullName)) return;

        try
        {
            string wlPath = System.IO.Path.Combine(DirectoryFullName, "RitualWhitelist.txt");
            string blPath = System.IO.Path.Combine(DirectoryFullName, "RitualBlacklist.txt");

            if (!System.IO.File.Exists(wlPath))
            {
                System.IO.File.WriteAllLines(wlPath, new[]
                {
                    "# RitualWhitelist.txt - One item name or partial keyword per line (case-insensitive)",
                    "# Lines starting with # or // are ignored. Example:",
                    "# Abyss Thread",
                    "# Divine Vessel"
                });
            }

            if (!System.IO.File.Exists(blPath))
            {
                System.IO.File.WriteAllLines(blPath, new[]
                {
                    "# RitualBlacklist.txt - One item name or partial keyword per line (case-insensitive)",
                    "# Matching items are completely ignored by RitualAdvisor. Example:",
                    "# Scroll of Wisdom",
                    "# Portal Scroll"
                });
            }

            ParseFilterFile(wlPath, _fileWhitelist);
            ParseFilterFile(blPath, _fileBlacklist);
        }
        catch (Exception ex)
        {
            LogError($"RitualAdvisor filter file error: {ex.Message}");
        }
    }

    private void OpenFilterFile(string fileName)
    {
        if (string.IsNullOrEmpty(DirectoryFullName)) return;

        try
        {
            LoadCustomFilterFiles();
            string filePath = System.IO.Path.Combine(DirectoryFullName, fileName);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = filePath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            LogError($"RitualAdvisor failed to open {fileName}: {ex.Message}");
        }
    }

    private static void ParseFilterFile(string filePath, List<string> targetList)
    {
        targetList.Clear();
        foreach (var rawLine in System.IO.File.ReadAllLines(filePath))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("//"))
                continue;

            var parts = line.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var part in parts)
            {
                if (part.Length >= 2)
                    targetList.Add(part);
            }
        }
    }

    private static bool MatchesFileList(string itemName, List<string> entries)
    {
        if (string.IsNullOrWhiteSpace(itemName) || entries == null || entries.Count == 0)
            return false;

        string cleanName = itemName.Split('|')[0].Trim();
        foreach (var entry in entries)
        {
            if (cleanName.Contains(entry, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void TrySyncLeagueAndFetch(bool forceRefresh = false)
    {
        if (!GameController.InGame || GameController.IsLoading) return;

        if (Settings.AutoDetectLeague.Value)
        {
            var serverLeague = GameController?.IngameState?.ServerData?.League;
            if (!string.IsNullOrWhiteSpace(serverLeague) &&
                !serverLeague.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
            {
                string cleanLeague = serverLeague
                    .Replace("SSF ", "", StringComparison.OrdinalIgnoreCase)
                    .Trim();

                if (!string.Equals(Settings.LeagueName.Value, cleanLeague, StringComparison.OrdinalIgnoreCase))
                {
                    Settings.LeagueName.Value = cleanLeague;
                }
            }
        }

        string targetLeague = Settings.LeagueName.Value?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(targetLeague)) return;

        bool leagueChanged = !string.Equals(_fetchedLeague, targetLeague, StringComparison.OrdinalIgnoreCase);

        if (!_isFetching && (forceRefresh || leagueChanged || _chaosPrices.Count == 0))
        {
            _isFetching = true;
            var token = _cts.Token;
            _activeFetchTask = Task.Run(() => RefreshPricesAsync(targetLeague, token), token);
        }
    }

    public override void Render()
    {
        if (!Settings.Enable || GameController.IsLoading || !GameController.InGame) return;

        var rw = GameController.IngameState.IngameUi.RitualWindow;
        if (rw == null || !rw.IsVisible) return;

        if (_chaosPrices.Count == 0 && !_isFetching)
            TrySyncLeagueAndFetch();

        int currentTribute = ReadCurrentTribute(rw);
        var (rerollCost, rerollsRemaining) = ReadRerollInfo(rw);
        var slots = rw.Items;
        if (slots == null || slots.Count == 0) return;

        var scoredItems = new List<ScoredRitualItem>();
        int unpricedHighValueCount = 0;
        ScoredRitualItem hoveredItem = null;

        var windowRect = GameController.Window.GetWindowRectangleTimeCache;
        var screenMousePos = Input.MousePosition + windowRect.TopLeft;
        var uiHover = GameController.IngameState.UIHover;

        foreach (var slot in slots)
        {
            var entity = slot?.Item;
            if (entity == null || !entity.IsValid) continue;

            string name = GetCleanItemName(entity);
                        bool isBlacklisted = MatchesFileList(name, _fileBlacklist) ||
                                 MatchesCustomList(name, Settings.ItemBlacklist.Value);
            if (isBlacklisted) continue;

            bool isWhitelisted = MatchesFileList(name, _fileWhitelist) ||
                                 MatchesCustomList(name, Settings.ItemWhitelist.Value);

            int stack = entity.GetComponent<Stack>()?.Size ?? 1;
            int cost = GetOrReadSlotCost(slot, name, stack);
            int rollPct = GetUniqueRollPerfection(entity);

            var modEval = Settings.HighlightSpecialMods.Value
                ? _modEvaluator.EvaluateItemMods(entity, Settings.SpecialModsChecklist)
                : new ModEvaluationResult();

            string lookupKey = NormalizeKey(name);
            if (!_chaosPrices.TryGetValue(lookupKey, out double unitPrice) && lookupKey.Contains('|'))
            {
                string baseGemKey = $"{lookupKey.Split('|')[0]}|1|0|false";
                _chaosPrices.TryGetValue(baseGemKey, out unitPrice);
            }

            double totalChaos = Math.Max(unitPrice * stack, modEval.EstimatedModChaosValue);
            if (isWhitelisted)
            {
                totalChaos = Math.Max(totalChaos, Settings.WhitelistChaosValue.Value);
            }

            if (cost == 0 && totalChaos >= Settings.MinChaosValue.Value)
                unpricedHighValueCount++;

            var scored = new ScoredRitualItem
            {
                Slot = slot,
                EntityAddress = entity.Address,
                Name = name,
                StackSize = stack,
                TributeCost = cost,
                UnitChaosValue = unitPrice,
                TotalChaosValue = totalChaos,
                RollPerfection = rollPct,
                ModEval = modEval,
                IsWhitelisted = isWhitelisted
            };

            scoredItems.Add(scored);

            bool isSlotHovered = slot.GetClientRectCache.Contains(screenMousePos) ||
                                 slot.GetClientRectCache.Contains(Input.MousePosition) ||
                                 (uiHover != null && (uiHover.Address == slot.Address || uiHover.Parent?.Address == slot.Address));

            if (isSlotHovered)
                hoveredItem = scored;
        }

        CheckAndPlaySoundAlerts(scoredItems);

        // 1. Best affordable basket
        var candidates = scoredItems
            .Where(x => x.TributeCost > 0 &&
                        x.TotalChaosValue >= Settings.MinChaosValue.Value &&
                        x.ChaosPer1kTribute >= Settings.MinChaosPer1kTribute.Value)
            .ToList();

        var recommendedBuy = SolveKnapsack(candidates, currentTribute);
        double totalBasketChaos = recommendedBuy.Sum(x => x.TotalChaosValue);
        int totalBasketTribute = recommendedBuy.Sum(x => x.TributeCost);

        // 2. High-value unaffordable items worth deferring
        var mustDeferItems = scoredItems
            .Where(x => x.TributeCost > currentTribute &&
                        x.TotalChaosValue >= Settings.MinDeferChaosValue.Value &&
                        x.ChaosPer1kTribute >= Settings.MinChaosPer1kTribute.Value)
            .OrderByDescending(x => x.TotalChaosValue)
            .ToList();

            // 3. Draw item slot borders & labels
        foreach (var item in scoredItems)
        {
            var rect = item.Slot.GetClientRectCache;
            bool isHighRollUnique = item.RollPerfection >= Settings.MinHighRollPercent.Value;

            if (recommendedBuy.Contains(item))
            {
                Graphics.DrawFrame(rect, Color.LimeGreen, 3);
                string tag = item.IsWhitelisted
                    ? $"BUY [WL] ({FormatChaos(item.TotalChaosValue)})"
                    : (isHighRollUnique ? $"BUY [{item.RollPerfection}%]" : $"BUY ({FormatChaos(item.TotalChaosValue)})");
                Graphics.DrawText(tag, rect.TopLeft + new Vector2(3, 3), Color.LimeGreen);
            }
            else if (item.TotalChaosValue >= Settings.MinChaosValue.Value && item.TributeCost == 0)
            {
                Graphics.DrawFrame(rect, Color.Cyan, 2);
                string tag = item.IsWhitelisted ? "HOVER [WL]" : $"HOVER ({FormatChaos(item.TotalChaosValue)})";
                Graphics.DrawText(tag, rect.TopLeft + new Vector2(3, 3), Color.Cyan);
            }
            else if (mustDeferItems.Contains(item))
            {
                int deferFee = (int)Math.Ceiling(item.TributeCost * 0.15);
                if (currentTribute >= deferFee)
                {
                    Graphics.DrawFrame(rect, Color.Yellow, 3);
                    Graphics.DrawText($"DEFER ~{deferFee}t ({FormatChaos(item.TotalChaosValue)})", rect.TopLeft + new Vector2(3, 3), Color.Yellow);
                }
                else
                {
                    Graphics.DrawFrame(rect, Color.DarkGoldenrod, 2);
                    Graphics.DrawText($"NEED {deferFee}t ({FormatChaos(item.TotalChaosValue)})", rect.TopLeft + new Vector2(3, 3), Color.DarkGoldenrod);
                }
            }
            else if (isHighRollUnique)
            {
                Graphics.DrawFrame(rect, Color.Magenta, 3);
                Graphics.DrawText($"ROLL {item.RollPerfection}% ({FormatChaos(item.TotalChaosValue)})", rect.TopLeft + new Vector2(3, 3), Color.Magenta);
            }
            else if (item.ModEval.HasSpecialTag)
            {
                Color modColor = item.ModEval.IsJackpotImplicit ? Color.HotPink : Color.DeepSkyBlue;
                Graphics.DrawFrame(rect, modColor, item.ModEval.IsJackpotImplicit ? 3 : 2);
                Graphics.DrawText(item.ModEval.SummaryTag, rect.TopLeft + new Vector2(3, 3), modColor);
            }
            else if (item.TotalChaosValue >= Settings.MinChaosValue.Value && item.TributeCost > 0)
            {
                Graphics.DrawFrame(rect, Color.DimGray, 1);
                string valLabel = FormatChaos(item.TotalChaosValue);
                var pillRect = new RectangleF(rect.Left + 2, rect.Top + 2, valLabel.Length * 7 + 6, 16);
                Graphics.DrawBox(pillRect, new Color(10, 10, 14, 200));
                Graphics.DrawText(valLabel, rect.TopLeft + new Vector2(4, 2), Color.LightGray);
            }
        }

        var rwRect = rw.GetClientRectCache;

        // 4. Draw Top Advice Window Banner
        if (Settings.ShowAdviceWindow.Value)
        {
            var panelPos = new Vector2(rwRect.Left + 20, Math.Max(10, rwRect.Top + 12));

            var topItemsSummary = string.Join(" | ", scoredItems
                .Where(x => x.TotalChaosValue > 0)
                .OrderByDescending(x => x.TotalChaosValue)
                .Take(3)
                .Select(x => $"{x.Name.Split('|')[0]}: {FormatChaos(x.TotalChaosValue)} ({(x.TributeCost > 0 ? x.TributeCost + "t" : "unhovered")})"));

            if (string.IsNullOrEmpty(topItemsSummary))
            {
                var rawNames = string.Join(", ", scoredItems.Take(4).Select(x => $"'{x.Name.Split('|')[0]}'"));
                topItemsSummary = $"No matches ({_chaosPrices.Count} prices for '{_fetchedLeague}') | Win: [{rawNames}]";
            }

            var affordableDefer = mustDeferItems.FirstOrDefault(x => currentTribute >= (int)Math.Ceiling(x.TributeCost * 0.15));

            string statusLine;
            Color bannerColor;

            if (_chaosPrices.Count == 0)
            {
                statusLine = $"[RitualAdvisor] Fetching prices for '{Settings.LeagueName.Value}'...";
                bannerColor = Color.Yellow;
            }
            else if (unpricedHighValueCount > 0)
            {
                statusLine = $"[RitualAdvisor] ACTION: HOVER {unpricedHighValueCount} CYAN item(s) to read Tribute cost";
                bannerColor = Color.Cyan;
            }
            else if (affordableDefer != null)
            {
                int fee = (int)Math.Ceiling(affordableDefer.TributeCost * 0.15);
                statusLine = $"[RitualAdvisor] ACTION: DEFER '{affordableDefer.Name.Split('|')[0]}' (~{fee}t for {FormatChaos(affordableDefer.TotalChaosValue)}) BEFORE REROLLING!";
                bannerColor = Color.Yellow;
            }
            else if (recommendedBuy.Count > 0 && totalBasketChaos >= Settings.MinRerollKeepValue.Value)
            {
                statusLine = $"[RitualAdvisor] ACTION: BUY {recommendedBuy.Count} item(s) ({totalBasketTribute}t -> ~{FormatChaos(totalBasketChaos)})";
                bannerColor = Color.LimeGreen;
            }
            else if (rerollCost > 0 && currentTribute >= rerollCost && rerollsRemaining > 0)
            {
                statusLine = $"[RitualAdvisor] ACTION: REROLL ({rerollCost}t | {rerollsRemaining} left) - Best basket (~{FormatChaos(totalBasketChaos)}) below {Settings.MinRerollKeepValue.Value}c";
                bannerColor = Color.Orange;
            }
            else if (recommendedBuy.Count > 0)
            {
                statusLine = $"[RitualAdvisor] ACTION: BUY {recommendedBuy.Count} item(s) (~{FormatChaos(totalBasketChaos)}) - Reroll: {rerollCost}t ({rerollsRemaining} left)";
                bannerColor = Color.LimeGreen;
            }
            else
            {
                statusLine = $"[RitualAdvisor] ACTION: SKIP / SAVE - Nothing >= {Settings.MinChaosValue.Value}c (Tribute: {currentTribute} | Reroll: {rerollCost}t, {rerollsRemaining} left)";
                bannerColor = Color.LightGray;
            }

            string topLine = $"Top: {topItemsSummary}";
            float maxTopWidth = Math.Max(Graphics.MeasureText(statusLine).X, Graphics.MeasureText(topLine).X);
            float topBoxWidth = Math.Max(460f, maxTopWidth + 20f);

            var boxRect = new RectangleF(panelPos.X - 6, panelPos.Y - 4, topBoxWidth, 42);
            Graphics.DrawBox(boxRect, new Color(15, 15, 20, 225));
            Graphics.DrawFrame(boxRect, bannerColor, 1);
            Graphics.DrawText(statusLine, panelPos, bannerColor);
            Graphics.DrawText(topLine, panelPos + new Vector2(0, 18), Color.White);
        }
        // 5. Draw Detailed Hover Breakdown Box below RitualWindow (and above XP bar)
        if (Settings.ShowHoverBreakdown.Value && hoveredItem != null)
        {
            string cleanName = hoveredItem.Name.Split('|')[0];
            string stackText = hoveredItem.StackSize > 1 ? $" (x{hoveredItem.StackSize})" : string.Empty;
            string rollSuffix = hoveredItem.RollPerfection >= 0 ? $"  [Roll Perfection: {hoveredItem.RollPerfection}%]" : string.Empty;
            string line1 = $"{cleanName}{stackText}{rollSuffix}";

            string line2 = hoveredItem.TotalChaosValue > 0
                ? $"Value: {FormatChaos(hoveredItem.TotalChaosValue)} ({FormatChaos(hoveredItem.UnitChaosValue)} each) | Cost: {hoveredItem.TributeCost:N0}t | Ratio: {hoveredItem.ChaosPer1kTribute:F2}c/1k"
                : $"Value: Unpriced (Not in poe.ninja catalog) | Cost: {hoveredItem.TributeCost:N0}t";

            if (hoveredItem.ModEval.HighlightedMods.Count > 0)
            {
                string modsText = string.Join(" | ", hoveredItem.ModEval.HighlightedMods.Take(2));
                line2 += $"  |  {modsText}";
            }

            string verdict;
            Color verdictColor;

            if (hoveredItem.RollPerfection >= Settings.MinHighRollPercent.Value)
            {
                verdict = $"VERDICT: HIGH ROLL ({hoveredItem.RollPerfection}% perfection) - Price-check rolls before skipping!";
                verdictColor = Color.Magenta;
            }
            else if (hoveredItem.ModEval.HasSpecialTag)
            {
                verdict = hoveredItem.ModEval.IsJackpotImplicit
                    ? $"VERDICT: JACKPOT IMPLICIT ({string.Join(", ", hoveredItem.ModEval.HighlightedMods)}) - Buy or Defer!"
                    : $"VERDICT: {hoveredItem.ModEval.SummaryTag} ({string.Join(", ", hoveredItem.ModEval.HighlightedMods)}) - Inspect base/mods!";
                verdictColor = hoveredItem.ModEval.IsJackpotImplicit ? Color.HotPink : Color.DeepSkyBlue;
            }
            else if (hoveredItem.TotalChaosValue <= 0)
            {
                verdict = "VERDICT: MANUAL CHECK (Rare/Unlisted item)";
                verdictColor = Color.LightGray;
            }
            else if (recommendedBuy.Contains(hoveredItem))
            {
                verdict = $"VERDICT: BUY (Optimal basket pick @ {hoveredItem.ChaosPer1kTribute:F2}c/1k)";
                verdictColor = Color.LimeGreen;
            }
            else if (mustDeferItems.Contains(hoveredItem))
            {
                int deferFee = (int)Math.Ceiling(hoveredItem.TributeCost * 0.15);
                verdict = currentTribute >= deferFee
                    ? $"VERDICT: DEFER (~{deferFee:N0}t fee - cannot afford {hoveredItem.TributeCost:N0}t buyout)"
                    : $"VERDICT: UN-DEFERABLE (Need ~{deferFee:N0}t, have {currentTribute:N0}t)";
                verdictColor = Color.Yellow;
            }
            else if (hoveredItem.TributeCost > currentTribute)
            {
                verdict = $"VERDICT: SKIP (Too expensive for {FormatChaos(hoveredItem.TotalChaosValue)} - below {Settings.MinDeferChaosValue.Value}c defer threshold)";
                verdictColor = Color.Orange;
            }
            else if (hoveredItem.TotalChaosValue >= Settings.MinChaosValue.Value && hoveredItem.ChaosPer1kTribute >= Settings.MinChaosPer1kTribute.Value)
            {
                verdict = "VERDICT: SKIP (Outranked by better Tribute-efficiency items in your budget)";
                verdictColor = Color.LightGray;
            }
            else if (hoveredItem.TotalChaosValue >= Settings.MinChaosValue.Value)
            {
                verdict = $"VERDICT: SKIP (Low efficiency: {hoveredItem.ChaosPer1kTribute:F2}c/1k vs {Settings.MinChaosPer1kTribute.Value}c/1k threshold)";
                verdictColor = Color.LightGray;
            }
            else
            {
                verdict = $"VERDICT: SKIP (Total value {FormatChaos(hoveredItem.TotalChaosValue)} below {Settings.MinChaosValue.Value}c minimum)";
                verdictColor = Color.LightGray;
            }

            float w1 = Graphics.MeasureText(line1).X;
            float w2 = Graphics.MeasureText(line2).X;
            float w3 = Graphics.MeasureText(verdict).X;
            float boxWidth = Math.Max(460f, Math.Max(w1, Math.Max(w2, w3)) + 24f);
            float boxHeight = 64f;

            float posX = Math.Max(10f, rwRect.Center.X - (boxWidth / 2f));
            float posY = Math.Min(rwRect.Bottom + 8f, windowRect.Bottom - boxHeight - 38f);

            var detailRect = new RectangleF(posX, posY, boxWidth, boxHeight);
            Graphics.DrawBox(detailRect, new Color(12, 12, 18, 235));
            Graphics.DrawFrame(detailRect, verdictColor, 2);

            Graphics.DrawText(line1, new Vector2(posX + 10, posY + 6), Color.White);
            Graphics.DrawText(line2, new Vector2(posX + 10, posY + 24), Color.Silver);
            Graphics.DrawText(verdict, new Vector2(posX + 10, posY + 42), verdictColor);
        }
    }



    private static string NormalizeKey(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return new string(s.Where(c => char.IsLetterOrDigit(c) || c == '|').ToArray()).ToLowerInvariant();
    }

    private static bool MatchesCustomList(string itemName, string rawList)
    {
        if (string.IsNullOrWhiteSpace(itemName) || string.IsNullOrWhiteSpace(rawList))
            return false;

        string cleanName = itemName.Split('|')[0].Trim();
        var entries = rawList.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var entry in entries)
        {
            if (entry.Length >= 2 && cleanName.Contains(entry, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }



    private int ReadCurrentTribute(Element rw)
    {
        string raw = FindFirstMatchingText(rw, t => t.Contains("Tribute Remaining", StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrEmpty(raw)) return 0;

        var digits = new string(raw.Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out int val) ? val : 0;
    }

    private (int cost, int remaining) ReadRerollInfo(Element rw)
    {
        if (rw.ChildCount <= 13) return (_cachedRerollCost, 0);

        var btn = rw.GetChildAtIndex(13);
        if (btn == null || btn.ChildCount < 2) return (_cachedRerollCost, 0);

        int remaining = 0;
        var remChild = btn.GetChildAtIndex(0);
        if (remChild != null && !string.IsNullOrWhiteSpace(remChild.Text))
        {
            var remDigits = new string(remChild.Text.Where(char.IsDigit).ToArray());
            int.TryParse(remDigits, out remaining);
        }

        var costChild = btn.GetChildAtIndex(1);
        var tooltip = costChild?.Tooltip;
        if (tooltip != null && tooltip.IsVisible)
        {
            string rawCost = FindFirstMatchingText(tooltip, t =>
                t.Contains("Cost:", StringComparison.OrdinalIgnoreCase) &&
                t.Contains("Tribute", StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrEmpty(rawCost))
            {
                var costDigits = new string(rawCost.Where(char.IsDigit).ToArray());
                if (int.TryParse(costDigits, out int parsedCost) && parsedCost > 0)
                    _cachedRerollCost = parsedCost;
            }
        }

        return (_cachedRerollCost, remaining);
    }

    private int GetOrReadSlotCost(NormalInventoryItem slot, string itemName, int stackSize)
    {
        var key = (slot.Item.Address, itemName, stackSize);
        if (_cachedTributeCosts.TryGetValue(key, out int cached) && cached > 0)
            return cached;

        var tooltip = slot.Tooltip;
        if (tooltip == null || !tooltip.IsVisible || tooltip.ChildCount == 0)
            return 0;

        var costs = new List<int>();
        int childCount = (int)tooltip.ChildCount;
        int startIdx = Math.Max(0, childCount - 3);
        for (int i = startIdx; i < childCount; i++)
        {
            CollectTributeValues(tooltip.GetChildAtIndex(i), costs);
        }

        if (costs.Count > 0)
        {
            int buyoutCost = costs.Max();
            _cachedTributeCosts[key] = buyoutCost;
            return buyoutCost;
        }

        return 0;
    }

    private void CollectTributeValues(Element root, List<int> results)
    {
        if (root == null) return;
        if (!string.IsNullOrWhiteSpace(root.Text))
        {
            var trimmed = root.Text.Trim();
            if (trimmed.EndsWith("x", StringComparison.OrdinalIgnoreCase) ||
                trimmed.All(c => char.IsDigit(c) || c == ',' || c == '.'))
            {
                var digits = new string(trimmed.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int val) && val >= 50 && val <= 100000)
                    results.Add(val);
            }
        }

        for (int i = 0; i < root.ChildCount; i++)
            CollectTributeValues(root.GetChildAtIndex(i), results);
    }

    private string FindFirstMatchingText(Element root, Func<string, bool> predicate)
    {
        if (root == null) return null;
        if (!string.IsNullOrWhiteSpace(root.Text) && predicate(root.Text))
            return root.Text;

        for (int i = 0; i < root.ChildCount; i++)
        {
            var found = FindFirstMatchingText(root.GetChildAtIndex(i), predicate);
            if (found != null) return found;
        }
        return null;
    }
    private HashSet<ScoredRitualItem> SolveKnapsack(List<ScoredRitualItem> items, int budget)
    {
        var result = new HashSet<ScoredRitualItem>();
        int n = items.Count;
        if (n == 0 || budget <= 0) return result;

        int scaledBudget = budget / 10;
        var dp = new double[n + 1, scaledBudget + 1];

        for (int i = 1; i <= n; i++)
        {
            int w = Math.Max(1, items[i - 1].TributeCost / 10);
            double v = items[i - 1].TotalChaosValue;

            for (int b = 0; b <= scaledBudget; b++)
            {
                dp[i, b] = dp[i - 1, b];
                if (w <= b && dp[i - 1, b - w] + v > dp[i, b])
                    dp[i, b] = dp[i - 1, b - w] + v;
            }
        }

        int rem = scaledBudget;
        for (int i = n; i > 0; i--)
        {
            if (Math.Abs(dp[i, rem] - dp[i - 1, rem]) > 1e-6)
            {
                var picked = items[i - 1];
                result.Add(picked);
                rem -= Math.Max(1, picked.TributeCost / 10);
            }
        }

        return result;
    }

    private string FormatChaos(double chaos)
    {
        if (_divineChaosValue > 0 && chaos >= _divineChaosValue)
            return $"{chaos / _divineChaosValue:F1} div";
        return $"{chaos:F1}c";
    }

    private int GetUniqueRollPerfection(Entity entity)
    {
        var mods = entity.GetComponent<Mods>();
        if (mods == null || mods.ItemRarity != ExileCore.Shared.Enums.ItemRarity.Unique)
            return -1;

        var itemMods = mods.ItemMods;
        if (itemMods == null || itemMods.Count == 0)
            return -1;

        double totalRatio = 0;
        int variableStatCount = 0;

        foreach (var mod in itemMods)
        {
            var record = mod?.ModRecord;
            var values = mod?.Values;
            var ranges = record?.StatRange;
            if (values == null || ranges == null) continue;

            int count = Math.Min(values.Count, ranges.Length);
            for (int i = 0; i < count; i++)
            {
                int min = ranges[i].Min;
                int max = ranges[i].Max;
                if (min == max) continue;

                // Handle both normal (min < max) and inverted negative ranges safely
                double lo = Math.Min(min, max);
                double hi = Math.Max(min, max);
                double val = Math.Clamp(values[i], lo, hi);

                double ratio = (val - lo) / (hi - lo);
                totalRatio += ratio;
                variableStatCount++;
            }
        }

        if (variableStatCount == 0) return -1;
        return (int)Math.Round((totalRatio / variableStatCount) * 100.0);
    }

        private void CheckAndPlaySoundAlerts(List<ScoredRitualItem> scoredItems)
    {
        if (!Settings.EnableSoundAlerts.Value || scoredItems.Count == 0)
            return;

        // Build a signature of the current Ritual shop so we only ping once per altar / reroll
        string currentSignature = string.Join("|", scoredItems.Select(x => $"{x.EntityAddress}:{x.Name}:{x.StackSize}"));
        if (string.Equals(_lastAlertShopSignature, currentSignature, StringComparison.Ordinal))
            return;

        _lastAlertShopSignature = currentSignature;

        bool hasJackpotImplicit = Settings.PingOnSpecialMods.Value &&
                                  scoredItems.Any(x => x.ModEval.IsJackpotImplicit);

        bool hasHighValueItem = scoredItems.Any(x => x.TotalChaosValue >= Settings.SoundAlertMinChaos.Value);

        bool hasSpecialBaseOrHighRoll = Settings.PingOnSpecialMods.Value &&
                                        scoredItems.Any(x => x.ModEval.HasSpecialTag || x.RollPerfection >= Settings.MinHighRollPercent.Value);
        
        bool hasWhitelisted = scoredItems.Any(x => x.IsWhitelisted);

        if (hasWhitelisted || hasJackpotImplicit || hasHighValueItem)
        {
            // Distinct crisp alert for big-ticket / jackpot items
            System.Media.SystemSounds.Exclamation.Play();
        }
        else if (hasSpecialBaseOrHighRoll)
        {
            // Lighter chime for Fractured / Synth / Corrupted implicit / High-Roll unique
            System.Media.SystemSounds.Asterisk.Play();
        }
    }


    private string GetCleanItemName(Entity entity)
    {
        var baseItem = GameController.Files.BaseItemTypes.Translate(entity.Path);
        string baseName = baseItem?.BaseName;

        if (string.IsNullOrWhiteSpace(baseName))
            baseName = entity.GetComponent<Render>()?.Name ?? string.Empty;

        var gemComp = entity.GetComponent<SkillGem>();
        if (gemComp != null)
        {
            int level = gemComp.Level;
            int quality = entity.GetComponent<Quality>()?.ItemQuality ?? 0;
            bool corrupted = entity.GetComponent<Base>()?.isCorrupted ?? false;

            int lookupLevel = (level == 20 || level == 21) ? level : 1;
            int lookupQual = quality >= 20 ? 20 : 0;
            return $"{baseName}|{lookupLevel}|{lookupQual}|{corrupted}";
        }

        var mods = entity.GetComponent<Mods>();
        var uniqueName = mods?.UniqueName;
        if (!string.IsNullOrEmpty(uniqueName))
        {
            int maxLinks = entity.GetComponent<Sockets>()?.LargestLinkSize ?? 0;
            return maxLinks >= 5 ? $"{uniqueName}|{maxLinks}" : uniqueName;
        }

        return baseName;
    }



    private async Task RefreshPricesAsync(string targetLeague, CancellationToken token)
    {
        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ExileApi-RitualAdvisor/1.0");

            string league = Uri.EscapeDataString(targetLeague);
            string exchangeBase = "https" + "://poe.ninja/poe1/api/economy/exchange/current/overview";
            string stashCurrencyBase = "https" + "://poe.ninja/poe1/api/economy/stash/current/currency/overview";
            string stashItemBase = "https" + "://poe.ninja/poe1/api/economy/stash/current/item/overview";

            var freshPrices = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            freshPrices[NormalizeKey("Chaos Orb")] = 1.0;

            // 1. Build server-official slug -> display name map from currencyDetails (ignoring stash prices completely)
            var serverSlugToName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var type in new[] { "Currency", "Fragment" })
            {
                if (token.IsCancellationRequested) return;
                await FetchCurrencyNameMapAsync(client, $"{stashCurrencyBase}?league={league}&type={type}", serverSlugToName, token);
            }

            // 2. Fetch 100% of currency/exchange prices from Faustus Exchange (primaryValue = exact Chaos per 1 unit)
            string[] exchangeTypes =
            {
                "Currency", "Fragment", "Scarab", "DivinationCard", "Omen",
                "Tattoo", "Oil", "Fossil", "Resonator", "Essence", "DeliriumOrb",
                "Thread", "Threads", "Artifact", "KalguuranRune", "AllflameEmber"
            };

            foreach (var type in exchangeTypes)
            {
                if (token.IsCancellationRequested) return;
                await FetchExchangeOverviewAsync(client, $"{exchangeBase}?league={league}&type={type}", serverSlugToName, freshPrices, token);
            }

            // 3. Fetch Stash Items (Uniques, Skill Gems, Invitations, Cluster Jewels, Unique Maps)
            string[] stashItemTypes =
            {
                "UniqueAccessory", "UniqueJewel", "UniqueFlask", "UniqueWeapon", "UniqueArmour", "SkillGem",
                "Thread", "Threads", "Invitation", "Memory", "Beast", "Incubator", "ClusterJewel", "UniqueMap",
                "Contract", "Blueprint"
            };

            foreach (var type in stashItemTypes)
            {
                if (token.IsCancellationRequested) return;
                await FetchStashItemOverviewAsync(client, $"{stashItemBase}?league={league}&type={type}", freshPrices, token);
            }

            if (token.IsCancellationRequested) return;

            if (freshPrices.Count > 0)
            {
                _chaosPrices.Clear();
                foreach (var kv in freshPrices)
                    _chaosPrices[kv.Key] = kv.Value;

                _fetchedLeague = targetLeague;
                _lastPriceFetch = DateTime.UtcNow;

                if (_chaosPrices.TryGetValue(NormalizeKey("Divine Orb"), out double divPrice) && divPrice > 0)
                    _divineChaosValue = divPrice;

                LogMessage($"RitualAdvisor: Loaded {_chaosPrices.Count} prices for '{targetLeague}'.", 5);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            _isFetching = false;
        }
    }

    private async Task FetchCurrencyNameMapAsync(HttpClient client, string url, Dictionary<string, string> slugToName, CancellationToken token)
    {
        try
        {
            using var response = await client.GetAsync(url, token);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return;

            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync(token);

            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("currencyDetails", out var details) || details.ValueKind != JsonValueKind.Array)
                return;

            foreach (var item in details.EnumerateArray())
            {
                string name = item.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
                string tradeId = item.TryGetProperty("tradeId", out var tradeProp) ? tradeProp.GetString() : null;
                if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(tradeId))
                {
                    slugToName[tradeId] = name;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            LogError($"RitualAdvisor currencyDetails error on {url}: {ex.Message}");
        }
    }

    private async Task FetchExchangeOverviewAsync(HttpClient client, string url, Dictionary<string, string> globalSlugMap, Dictionary<string, double> targetDict, CancellationToken token)
    {
        try
        {
            using var response = await client.GetAsync(url, token);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return;

            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync(token);

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var idToName = new Dictionary<string, string>(globalSlugMap, StringComparer.OrdinalIgnoreCase);

            if (root.TryGetProperty("core", out var core) && core.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in core.EnumerateObject())
                {
                    if (prop.Value.ValueKind != JsonValueKind.Array) continue;

                    foreach (var item in prop.Value.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object) continue;
                        if (!item.TryGetProperty("name", out var nameProp)) continue;

                        string name = nameProp.GetString();
                        if (string.IsNullOrEmpty(name)) continue;

                        foreach (var field in item.EnumerateObject())
                        {
                            if (field.Name != "name" && field.Value.ValueKind == JsonValueKind.String)
                            {
                                string keyVal = field.Value.GetString();
                                if (!string.IsNullOrEmpty(keyVal))
                                    idToName[keyVal] = name;
                            }
                        }
                    }
                }
            }

            if (!root.TryGetProperty("lines", out var lines) || lines.ValueKind != JsonValueKind.Array)
                return;

            foreach (var line in lines.EnumerateArray())
            {
                string id = line.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
                if (string.IsNullOrEmpty(id)) continue;

                double chaos = line.TryGetProperty("primaryValue", out var valProp) ? valProp.GetDouble() : 0;
                if (chaos <= 0) continue;

                targetDict[NormalizeKey(id)] = chaos;
                if (idToName.TryGetValue(id, out var mappedName))
                {
                    targetDict[NormalizeKey(mappedName)] = chaos;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            LogError($"RitualAdvisor exchange error on {url}: {ex.Message}");
        }
    }



    private async Task FetchStashItemOverviewAsync(HttpClient client, string url, Dictionary<string, double> targetDict, CancellationToken token)
    {
        try
        {
            using var response = await client.GetAsync(url, token);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return;

            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync(token);

            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("lines", out var lines)) return;

            foreach (var line in lines.EnumerateArray())
            {
                string name = line.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
                double chaos = line.TryGetProperty("chaosValue", out var valProp) ? valProp.GetDouble() : 0;
                if (string.IsNullOrEmpty(name) || chaos <= 0) continue;

                // 1. SkillGem: key by level/quality/corrupted
                if (line.TryGetProperty("gemLevel", out var lvlProp))
                {
                    int lvl = lvlProp.GetInt32();
                    int qual = line.TryGetProperty("gemQuality", out var qualProp) ? qualProp.GetInt32() : 0;
                    bool corr = line.TryGetProperty("corrupted", out var corrProp) && corrProp.GetBoolean();

                    string gemKey = NormalizeKey($"{name}|{lvl}|{qual}|{corr}");
                    if (!targetDict.TryGetValue(gemKey, out double existingGem) || chaos < existingGem)
                        targetDict[gemKey] = chaos;

                    continue;
                }

                // 2. Linked Weapons/Armour (5L / 6L): store separately so they don't overwrite 0-4L prices
                int links = line.TryGetProperty("links", out var linksProp) ? linksProp.GetInt32() : 0;
                if (links >= 5)
                {
                    string linkedKey = NormalizeKey($"{name}|{links}");
                    if (!targetDict.TryGetValue(linkedKey, out double existingLinked) || chaos < existingLinked)
                        targetDict[linkedKey] = chaos;

                    continue;
                }

                // 3. Base Uniques / Items: keep lowest standard listing to avoid corrupted/outlier inflation
                string normName = NormalizeKey(name);
                if (!targetDict.TryGetValue(normName, out double existing) || chaos < existing)
                    targetDict[normName] = chaos;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            LogError($"RitualAdvisor stash error on {url}: {ex.Message}");
        }
    }



}
