# XafToolbar: two ways to stop XAF Blazor toolbars from overflowing

A proof of concept on **DevExpress XAF 26.1.7** (Blazor Server, EF Core, SQLite), .NET 8.
It has two projects: `XafToolbar.Module` (platform-agnostic) and `XafToolbar.Blazor.Server`.

The app has one business object, `Sample` (Name, Status, Date), seeded with 20 records. Four ViewControllers
(Status, Date, Tools, Export) add 13 commands to every `Sample` ListView and DetailView.

## Screenshots

**Before**: 13 SimpleActions with adaptivity off, at 1280px. The toolbar runs off the page.

![Before: overflowing toolbar at 1280px](docs/screenshots/before-list-1280.png)

**After** (Part A + Part B), at 1280px: four dropdowns with captions, and everything fits.

![After: grouped, adaptive toolbar at 1280px](docs/screenshots/after-list-1280.png)

**After**, at 800px: Status stays (priority 0), and Tools, Export and Date move into "…".

![After: collapsed toolbar at 800px](docs/screenshots/after-list-800.png)

**Part A item hiding**: with a Closed record selected, the Status dropdown hides Close and shows Reopen.

![Status dropdown with a Closed record selected](docs/screenshots/after-status-closed-selected.png)

## The finding that shapes this PoC

**In XAF 26.1, the view toolbar no longer overflows out of the box.** `DxToolbar` ships with
`AdaptivityAutoHideRootItems = true` and `AdaptivityAutoCollapseItemsToIcons = true` (see `DxToolbar.razor.cs` in the
DevExpress.Blazor 26.1 sources), and XAF's `DxToolbarModel` leaves both unset.

With 13 SimpleActions, stock 26.1 therefore:
- turns every action into a captionless icon at 1280px;
- moves actions into "…" from the right at 800px.

The problem in 26.1 is unreadable icon rows and the wrong actions disappearing, not a horizontal scrollbar. To show the
classic overflow, the before state turns adaptivity **off** on purpose (`Adaptivity: "Off"`).

## Switching between states

`XafToolbar.Blazor.Server/appsettings.json`:

```jsonc
"ToolbarDemo": {
  "UseDropdowns": true,    // Part A
  "Adaptivity": "Tuned"    // Part B: "Off" | "Default" | "Tuned"
}
```

Restart the app after a change. The same keys also work on the command line, e.g.
`XafToolbar.Blazor.Server.exe --ToolbarDemo:UseDropdowns=false --ToolbarDemo:Adaptivity=Off`.

| State | UseDropdowns | Adaptivity | 1280px | 800px |
|---|---|---|---|---|
| **Before** (overflow) | false | Off | toolbar is 2152px wide, page scrolls sideways | same |
| Stock XAF 26.1 | false | Default | fits, all 13 actions icon-only | fits, rightmost actions in "…" |
| Part A only | true | Default | fits with captions (4 dropdowns) | fits, Export/Date in "…" |
| Part B only | false | Tuned | fits; Status actions keep captions, rest in "…" | fits |
| **A + B** (default config) | true | Tuned | fits with captions | fits; Status stays, Tools/Export/Date in "…" |

The screenshots for each state are in `docs/screenshots/<state>-<list|detail>-<width>.png`.

## Part A: merge related actions into dropdowns

`XafToolbar.Module/Controllers/SampleCommandsController.cs` is the base class. `SampleControllers.cs` holds the four
controllers.

- Each controller declares its commands once: id, caption, image and optional criteria.
- With `UseDropdowns` on, the base class creates **one `SingleChoiceAction`** per group:
  `ItemType = ItemIsOperation`, `ShowItemsOnClick = true`, one `ChoiceActionItem` per command.
- With it off, the base class creates **one `SimpleAction`** per command (the before state).
- Both routes call the same `Execute(commandId, samples)`, and each controller dispatches with a `switch` on the item
  id (const strings, no if-chain).
- **Hiding one item but keeping the rest:** a `SimpleAction` has `TargetObjectsCriteria`, but a `ChoiceActionItem` has
  no per-item criteria. The base class therefore sets `item.Active["FitsSelection"]` itself. It does this by evaluating
  the command's `CriteriaOperator` against every selected object with `ObjectSpace.IsObjectFitForCriteria`, at three
  points:
  - on `View.SelectionChanged`, which a DetailView also raises on record navigation;
  - on `ObjectSpace.ObjectChanged` for a selected object, so a Status edit in the DetailView editor counts;
  - after each execute.
- Example: select a Closed record and the Status dropdown shows Activate / Put on hold / Reopen, with Close hidden.
  Select an Active one and Reopen is hidden instead. `tools/ToolbarSmoke.cs` checks both cases, in the ListView and
  across DetailView record navigation.
- Commands commit in a ListView only. In a DetailView the change joins the user's pending edit and is saved with
  Save: `CommitChanges` is ObjectSpace-wide and would otherwise also save unsaved edits.
- A command can be `ListViewOnly`, for example Duplicate. In a DetailView its copies would sit unsaved until Save. A
  ListView-only SimpleAction gets `TargetViewType = ListView`; a ListView-only dropdown item gets
  `item.Active["ListViewOnly"]`.

## Part B: toolbar overflow behaviour

`XafToolbar.Blazor.Server/Controllers/ToolbarAdaptivityController.cs` is one plain `Controller` for all view toolbars.
A plain `Controller` runs in every frame: the tab windows, popups, and nested frames (a DetailView's collection
ListViews, where `NestedFrameTemplate` is also an `ITemplateToolbarProvider`).

- On `Frame.TemplateChanged`, if the template is an `ITemplateToolbarProvider` with a toolbar, it sets
  `Toolbar.ToolbarModel` (`DxToolbarModel`):
  - `AdaptivityAutoHideRootItems = true`
  - `AdaptivityAutoCollapseItemsToIcons = true`
  - `AdaptivityMinRootItemCount = 2`
- In `OnActivated`, and again on `Frame.TemplateChanging` (before XAF binds the toolbar), it subscribes to
  `action.CustomizeControl` for the Sample actions. When `e.Control` is a
  `DxActionItemActionControlBase<DxToolbarItemModel>` (a toolbar item, not the context-menu copy), it sets
  `Model.AdaptivePriority`.
- Priorities are kept in one table keyed by the owning controller type (`typeof(SampleStatusController)` = 0, Date
  1500, Tools 2000, Export 3000). A renamed action id can't silently drop its priority, and a renamed controller breaks
  the build. **Higher values move into "…" first.** Every other action keeps XAF's model default of 1000, so
  New/Delete/Refresh outlive Tools and Export.
- **In a real app, put the priorities in the model instead.** `IModelActionBlazor.AdaptivePriority` can be set per
  action in `Model.xafml`, or from code in a `ModelNodesGeneratorUpdater`. The `CustomizeControl` code then reduces to
  the three DxToolbarModel settings above. This PoC uses `CustomizeControl` because the brief asked for it.
- The type and member names were checked against the installed 26.1.7 sources; the controller's header comment lists
  each one with its file.

## XAF API limits found

1. **Adaptivity is already on by default in 26.1** (see above). Part B's flags restate the defaults. Its real levers
   are `AdaptivityMinRootItemCount` and `AdaptivePriority`.
2. **`AdaptivePriority` has two writers.**
   - XAF's `CustomizeActionControlController` copies the model value `IModelActionBlazor.AdaptivePriority` (default
     1000) onto each toolbar item at bind time.
   - `ActionControlsSiteController` raises `action.CustomizeControl` after binding, so the code value wins.
   - Without code, the same priority can be set per action in the Model Editor (`ActionDesign > Actions > <id> >
     AdaptivePriority`).
3. **No per-item criteria on `ChoiceActionItem`**: item visibility has to be computed by hand (see Part A).
4. **The generated `Model.xafml` sets `FormStyle="Ribbon"`.** Actions then render in a DxRibbon, not a DxToolbar, so
   none of Part B applies. This PoC sets `FormStyle="Standard"`, a model option rather than a template change.
5. **TabbedMDI:** `ApplicationWindowTemplate.Toolbar` is `null` there. The view toolbar belongs to each tab's
   `DetailFormTemplate`, which is why the controller looks for `ITemplateToolbarProvider` on every frame.
6. **Nested frames** (a DetailView's collection ListViews) are not Windows, so a `WindowController` doesn't reach them.
   The controller is a plain `Controller` for that reason, which brings two traps:
   - Its `Active` list starts empty, so setting an `Active` key in the constructor activates it before it has a
     Frame. Set the key in `OnFrameAssigned`.
   - It activates during `Frame.RegisterController`. At frame creation `Frame.Controllers` is already complete
     (`Frame.Initialize` adds every controller before registering any), but a controller registered later is not seen
     in `OnActivated`. The controller re-collects actions on `Frame.TemplateChanging` to cover that.

   Sample has no collections, so the nested-frame path is verified in source only, not at runtime.
7. **Dropdown captions take space**: a SingleChoiceAction with `ShowItemsOnClick` renders caption + chevron. At 800px
   the adaptive toolbar collapses it to icon + chevron, as with any other item.

## Running it

```
cd XafToolbar.Blazor.Server
dotnet build
set ASPNETCORE_ENVIRONMENT=Development
bin\Debug\net8.0\XafToolbar.Blazor.Server.exe --updateDatabase --forceUpdate --silent
bin\Debug\net8.0\XafToolbar.Blazor.Server.exe --urls http://127.0.0.1:5199
```

The first exe line creates and seeds the SQLite database `XafToolbar` next to the project. Development mode is needed
to serve the DevExpress static web assets from a build (rather than a publish).

Smoke check against the running app (C# Playwright, .NET 10 SDK, a file-based app outside the solution):

```
dotnet run tools/ToolbarSmoke.cs -- after --expect-fit --dropdowns
dotnet run tools/ToolbarSmoke.cs -- before --expect-overflow
```

It measures the toolbar against the viewport at 1280px and 800px on the ListView and the DetailView and writes
screenshots. In dropdown mode it also checks item hiding and runs two Status commands.

## License

MIT, see [LICENSE](LICENSE). This covers the code in this repository only. DevExpress XAF and DevExpress Blazor are
commercial products: building or running the app needs your own DevExpress license.
