# RitualAdvisor

A real-time economy valuation and decision-support overlay plugin for **Path of Exile** (built for **ExileAPI / ExileCore**). **RitualAdvisor** parses live in-game Ritual Altar UI memory structures, cross-references live market pricing from `poe.ninja`, evaluates item mod roll perfection and special implicits, and solves a constrained optimization problem to recommend optimal Tribute spending, deferrals, and shop rerolls.

---

## Key Features & Technical Highlights

### 1. Constrained Tribute Optimization (0/1 Knapsack Solver)
* **Optimal Basket Selection:** Models Ritual Tribute spending as a dynamic-programming **0/1 Knapsack problem** (`O(N * W)`), maximizing total Chaos Orb return within the player's available Tribute budget while enforcing minimum item value and Chaos-per-1,000-Tribute efficiency thresholds.
* **Deferral Protection & Reroll Logic:** Automatically computes the `15%` deferral fee on unaffordable high-value items and overrides reroll recommendations whenever an affordable deferral would otherwise be lost.
* **Live UI Tree Inspection:** Traverses ExileCore's `RitualWindow` element hierarchy to read remaining Tribute, remaining reroll charges, reroll Tribute cost, and cached per-slot buyout costs without redundant network or disk overhead.

### 2. Multi-Endpoint Market Pricing Engine
* **Server-Grounded Currency Mapping:** Synchronizes `poe.ninja`'s `currencyDetails` (`tradeId` → display name) with live Faustus Currency Exchange rates (`primaryValue`) to eliminate slug mismatches and inverted bulk-listing outliers.
* **Variant-Aware Item Keys:** Distinguishes Skill Gems by level, quality, and corruption state (`Name|Level|Quality|Corrupted`) and separates 5-link / 6-link Unique weapons and body armours (`Name|Links`) from unlinked base variants.
* **Rate-Limit Friendly Caching:** Performs a single asynchronous fetch on session initialization with cancellation-safe lifecycle cleanup (`AssemblyLoadContext` unload-safe) and an on-demand manual refresh trigger.

### 3. Local Mod Evaluation & Roll Perfection Framework
* **Unique Roll Perfection Analyzer:** Evaluates variable explicit modifiers on Unique items against their underlying `ModRecord.StatRange` bounds in memory, flagging high-roll drops (`>= 85%` perfection) that exceed median market floor prices.
* **Extensible Mod Valuation Architecture (`IModValueProvider`):** Includes a modular evaluator (`DefaultRitualModEvaluator`) with user-configurable checklists for **Fractured**, **Synthesised**, **Corrupted Implicit**, and high-value **Jackpot Implicits** (e.g., `+1 Maximum Charges`, `+1 Arrow`, `Enemies Explode`), designed to integrate external mod-tier pricing providers.

### 4. Customizable Filtering, HUD & Audio Alerts
* **Dynamic Auto-Sized HUD:** Renders color-coded slot borders (`BUY`, `DEFER`, `HOVER`, `HIGH ROLL`, `SPECIAL IMPLICIT`), a top shop action banner, and a cursor-tracked bottom breakdown panel sized dynamically via `Graphics.MeasureText`.
* **File-Based Whitelist & Blacklist:** Auto-generates `RitualWhitelist.txt` and `RitualBlacklist.txt` with one-click editor launch and reload controls in the `F12` settings menu.
* **Deduplicated Audio Alerts:** Uses shop-state hashing to play non-intrusive system chimes once per shop open or reroll when jackpot implicits, whitelisted items, or high-value drops appear—regardless of current Tribute balance.

---

## Installation (ExileAPI Plugin Updater)

1. Open ExileAPI (`Loader.exe`) and navigate to the **Plugin Updater** settings.
2. Add a new repository using this URL:
   ```text
   https://github.com/Avidhero/RitualAdvisor
   ```
3. Enable **RitualAdvisor** in your `F12` plugin menu. Prices will sync automatically once in-game.

---

## Configuration (`F12` Settings)

| Setting | Description |
| :--- | :--- |
| **AutoDetectLeague / LeagueName** | Automatically syncs with your active PoE league or allows manual override. |
| **MinChaosValue** | Minimum stack value (in Chaos) required for an item to be considered for purchase. |
| **MinDeferChaosValue** | Minimum value required to trigger yellow **DEFER** protection when unaffordable. |
| **MinChaosPer1kTribute** | Minimum Chaos-per-1,000-Tribute efficiency ratio required to buy or defer. |
| **MinRerollKeepValue** | Minimum optimal basket value required to recommend buying instead of rerolling. |
| **MinHighRollPercent** | Roll perfection threshold (`50%–100%`) for highlighting well-rolled Uniques. |
| **SpecialModsChecklist** | Granular checkboxes controlling visual highlights and sound pings for Fractured, Synthesised, Corrupted, and Jackpot implicits. |
| **OpenWhitelistFile / OpenBlacklistFile** | Opens `RitualWhitelist.txt` or `RitualBlacklist.txt` directly in your default text editor. |

---

## Tech Stack
* **Language & Runtime:** C# / .NET (`net10.0-windows`)
* **Framework & Graphics:** ExileCore (ExileAPI), SharpDX (`Vector2`, `RectangleF`)
* **Networking & Serialization:** `HttpClient` (`async/await` with `CancellationToken`), `System.Text.Json`
