# POC-001 implementation review, round 1

REVIEW ONLY. Make no file changes, run no state-changing git, start no processes or builds. Never open
`appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The working tree of `C:\Projects\XafToolbar` (a new repo, no commits yet): an XAF Blazor 26.1.7 (EF Core, SQLite)
proof of concept for toolbar overflow. Generated template files were left alone apart from the five listed below.

PoC files (read all of them):
- `XafToolbar.Module/BusinessObjects/Sample.cs`
- `XafToolbar.Module/ToolbarDemoOptions.cs`
- `XafToolbar.Module/Controllers/SampleCommandsController.cs` (Part A base class)
- `XafToolbar.Module/Controllers/SampleControllers.cs` (four controllers)
- `XafToolbar.Blazor.Server/Controllers/ToolbarAdaptivityController.cs` (Part B)
- `tools/ToolbarSmoke.cs` (C# Playwright smoke script, file-based app, not in the solution)
- `README.md`

Template files changed: `XafToolbar.Module/BusinessObjects/XafToolbarDbContext.cs` (DbSet),
`XafToolbar.Module/DatabaseUpdate/Updater.cs` (seed), `XafToolbar.Blazor.Server/Startup.cs` (reads the switch),
`XafToolbar.Blazor.Server/appsettings.json` (`ToolbarDemo` section), `XafToolbar.Blazor.Server/Model.xafml`
(`FormStyle="Standard"`).

DevExpress sources for verification: `C:\Program Files\DevExpress 26.1\Components\Sources\DevExpress.ExpressApp\`
(XAF) and `C:\Program Files\DevExpress 26.1\Components\Sources\Blazor\DevExpress.Blazor\` (DxToolbar).

## The design

The brief:
- A "before" state with 12+ SimpleActions from 3-4 ViewControllers, behind an appsettings switch.
- Part A: related actions merged into SingleChoiceActions (ItemIsOperation, ShowItemsOnClick) with a switch on the item
  Id, and one item hidden via `ChoiceActionItem.Active` plus selection/criteria.
- Part B: DxToolbar adaptivity (AdaptivityAutoHideRootItems, AdaptivityMinRootItemCount,
  AdaptivityAutoCollapseItemsToIcons) plus per-action AdaptivePriority via `action.CustomizeControl`, all in one
  reusable WindowController.
- The build must have 0 warnings and must not change templates or Razor pages.

The README's "XAF API limits found" section and the controller's header comment state what was checked in source.
Verified at runtime (the smoke script, all passing):
- the before state overflows at 1280px;
- A+B and B-only fit at 1280px and 800px on ListView and DetailView;
- Status item hiding works for Closed and Active selections;
- two Status commands execute.

## Earlier rounds

None. This is round 1.

## Assumption register

None for this repo.

## Accepted for now, do not report (unless this change makes one worse; then say how)

- Static `ToolbarDemoOptions` (app-wide switch read at startup; restart to change).
- Export commands only report the size of the generated text; there is no file download.
- `WindowController` does not reach nested frames (documented in code and README).
- The smoke script mutates the dev SQLite database (Status of Sample 01, which it restores).

## Scope

Correctness of the Part A and Part B code against the 26.1 XAF/DevExpress.Blazor sources, the event-order claims, and
whether the README states anything that is false. Not wanted: style, naming, features deferred to later cards.

## Questions

1. Earlier-round findings: none exist; answer "n/a".
2. `ToolbarAdaptivityController` subscribes to `CustomizeControl` in `OnActivated`, for the actions of every controller
   in `Frame.Controllers`.
   - In XAF 26.1 Blazor TabbedMDI, is a WindowController activated before `ActionControlsSiteController` handles
     `Frame.TemplateChanged`, so that `CustomizeControl` reaches it?
   - Are actions re-bound (CustomizeControl raised again, or AdaptivePriority re-copied from the model) when the
     window's view changes or a toolbar item is re-created, so the priority would be lost?
   - Cite file:line.
3. Can `Frame.Template` already be set when the controller activates, and can it later change without
   `TemplateChanged` firing, so that `ConfigureToolbar` misses the real toolbar?
4. `SampleCommandsController.UpdateItemVisibility`:
   - Is `View.SelectionChanged` raised for a DetailView when its current object changes (e.g. record navigation
     Next/Previous)? If not, Close/Reopen show stale visibility in a DetailView. Cite the source.
   - Does `ObjectSpace.IsObjectFitForCriteria` with an enum `BinaryOperator` work on EF Core objects?
5. Before state: does `TargetObjectsCriteria = criteria.ToString()` with an enum `BinaryOperator` round-trip to a
   criteria string XAF parses correctly (`##Enum#...#`)?
6. Commands run on `e.SelectedObjects` and then call `ObjectSpace.CommitChanges()`. In a DetailView with unsaved user
   edits, this silently commits those edits too. Is that a data-safety issue worth a fix in a PoC (e.g.
   `ConfirmUnsavedChanges` or a commit only in ListView)?
7. Is any claim in README.md false or unverified against the 26.1 sources (especially limits 1, 2, 5)?
8. Every ASSUMPTION the design depends on: name the test that proves it, or say none exists.

## Finding format

For each finding:
- severity: BLOCKING (a leak, data loss, more open than the spec, injection, or a wrong claim the design rests on),
  SHOULD-FIX or ACCEPTED-RISK;
- file and line;
- the concrete input that goes wrong;
- a fix;
- VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line must be exactly: `BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n`
