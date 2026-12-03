All verification is done. Here is the review.

---

# POC-002 round 1 — implementation review

Review-only: no files changed, nothing built or run, no git state touched. All citations are against the installed 26.1.7 sources under `C:\Program Files\DevExpress 26.1\Components\Sources`.

## 1. Earlier-round findings

- **POC-001 F1 (`CommitInListView`) — FIXED, still holds.** `SampleCommandsController.cs:60-64` commits only when `View is ListView`; unchanged by this diff. Smoke check present (`tools/ToolbarSmoke.cs:67-70`, "Save enabled after Status > Put on hold"). Note (not a regression): in a *nested* ListView inside a DetailView the ObjectSpace is the parent's, so a commit there would still be ObjectSpace-wide — but that path is unchanged by this diff and Sample has no collections (`Sample.cs`: only Name/Status/Date).
- **POC-001 F2 (DetailView item hiding untested at runtime) — FIXED.** Smoke now covers DetailView record navigation (`ToolbarSmoke.cs:59-61`) and, new, the editor-edit path (`ToolbarSmoke.cs:73-79`).

## 2. Plain `Controller` in nested frames and list property editors

- Plain controllers **are** created for nested frames: `XafApplication.CreateNestedFrame` → `CreateControllers(typeof(Controller), true, null, view)` (`XafApplication.cs:2378-2383`), and only `ViewController`s are view-filtered (`Core/SharedControllersManager.cs:185-197`), so `ToolbarAdaptivityController` and `ActionControlsSiteController` (a plain `Controller`, `SystemModule/ActionControlsSiteController.cs:49`) both exist in every nested frame. VERIFIED.
- **`Frame.TemplateChanging` ordering — VERIFIED.** `Frame.SetTemplate` raises `OnTemplateChanging()` *before* assigning the template and `OnTemplateChanged()` (`Frame.cs:402-417`, events at 408/411). Binding happens in `ActionControlsSiteController.Frame_TemplateChanged` → `SetupActionControlsSite` → `BindActionControlsToActions` then `RaiseCustomizeControl` (`ActionControlsSiteController.cs:61-81`), subscribed in its own `OnActivated` (lines ~143-147). Since TemplateChanging always precedes every TemplateChanged handler, the `CustomizeControl` subscription made in `Frame_TemplateChanging` is always in place before any bind — regardless of controller registration order. VERIFIED.
- **Template set after registration:** windows/popups set the template after the window ctor (`Pages/MainPage.razor.cs:297`, `BlazorMdiWindow.cs:454`, `Services/IPopupWindowsManager.cs:73`); `ListPropertyEditor.CreateControlCore` does `InitializeFrame(); frame.CreateTemplate();` (`Editors/ListPropertyEditor.cs:162-163`). VERIFIED.
- **`ConfigureToolbar` is reached for `NestedFrameTemplate`:** `BlazorApplication.CreateTemplate` returns `NestedFrameTemplate` for `TemplateContext.NestedFrame` (`BlazorApplication.cs:160-161`); it implements `ITemplateToolbarProvider` with a non-null `Toolbar` (`Templates/NestedFrameTemplate.cs:44-45`), and `ITemplateToolbarProvider.Toolbar` is a `DxToolbarAdapter` with `ToolbarModel` (`Templates/ITemplateToolbarProvider.cs:41-44`, `Templates/Toolbar/DxToolbarAdapter.cs:50-56`). Source-verified only — no runtime test (Sample has no collections), as the README states. VERIFIED (source).
- **ComboBox/TagBox/Lookup editors:** their nested frames (`ComboBoxListPropertyEditor.cs:150-154`, `TagBoxListPropertyEditor.cs:186-196`, `LookupPropertyEditor.cs:328-329`) never call `CreateTemplate()`, so `Frame.Template` stays null: TemplateChanging/Changed never fire, `ConfigureToolbar` no-ops on the null guard, and no bind/CustomizeControl ever happens. Nothing breaks; the toolbar treatment simply doesn't apply there (they have no toolbar). VERIFIED.

## 3. Window: `OnFrameAssigned` → Active key → Frame key — safe, no double activation, VERIFIED

- `Controller.SetFrame` assigns `this.frame` *before* `OnFrameAssigned()` (`Controller.cs:93-104`), so setting `Active["ToolbarDemo:Adaptivity"]` in `OnFrameAssigned` activates with `Frame != null` — the constructor-NRE trap is real (`Controller` ctor: `activeList = new BoolList(false, And, ThrowException)`, `Controller.cs:~197`; `activeList_ResultValueChanged` → `OnActivated`, lines 66-77) and the fix is correct.
- No double activation: `BoolList.SetItemValue` only acts when the value changes, and `EndUpdate` raises only when the result changed (`Utils/BoolList.cs:124-135, 186-199`). `RegisterController` then sets the `"Frame"` key (`Frame.cs:324-326`) — result stays true, no event, one `OnActivated`. VERIFIED.
- Activate after TemplateChanging fired: impossible in this app — all controllers are created in the Frame/Window ctor and every template is set afterwards (citations in Q2). Residual assumption (no test): a controller registered late via the public `Frame.RegisterController` after the first `SetTemplate` would miss the initial bind's `RaiseCustomizeControl`; it self-heals on the next `TemplateChanged` because `SetupActionControlsSite` re-raises `CustomizeControl` for all controls each time (`ActionControlsSiteController.cs:67-81`). No such late registration exists here.

## 4. `ObjectSpace.ObjectChanged` during view close — no throw path found, VERIFIED (source)

- Unsubscribe happens in `OnDeactivated`, which always runs while `View != null`: `ViewController.SetView(null)` clears the Active key before nulling `view` (`ViewController.cs:313-318`); `Frame.Dispose` deactivates controllers (`Active.SetItemValue("Frame", false)`) before disposing the view (`Frame.cs:339-370`); `Frame.SetView` calls `DeactivateViewControllers()` before `DisposeView(oldView)` (`Frame.cs:464-473`). So the handler is removed before the view/ObjectSpace events are torn down (`BaseObjectSpace` nulls `ObjectChanged` on dispose, `BaseObjectSpace.cs:300`).
- The getters are defensive anyway: `ListView.SelectedObjects` returns an empty collection when `Editor == null` and `Editor` never throws (`ListView.cs:864-871, 890-891`); `DetailView.SelectedObjects` returns `CurrentObject` (`DetailView.cs:253-259`); `IsObjectFitForCriteria` returns null on exception and the code tests `== true` (`BaseObjectSpace.cs:859-879`).
- Residual assumption (no test, no counterexample found): no `ObjectChanged` fires in the window where a ListView's editor is disposed but the frame is still alive. `ObjectChanged` is raised from `Object_PropertyChanged` (`BaseObjectSpace.cs:75-77`).

## 5. `item.Active["ListViewOnly"]` on same-frame view-type change — holds, VERIFIED (source)

A same-frame view change goes through `DeactivateViewControllers()` → `SetView(null)` → `OnDeactivated`, then `ActivateViewControllers()` → `SetView(view)` → `OnActivated` (`Frame.cs:440-483`, `ViewController.cs:313-337`; soft view changing only toggles `SkipSelectionContextEvents`, `ViewController.cs:409-421`). `OnActivated` re-sets `Active["ListViewOnly"] = View is ListView` (`SampleCommandsController.cs:69-71`), so the key tracks the current view. The SimpleAction route uses `TargetViewType` (`ActionBase.cs:747`), re-evaluated via `IsFitToView` in `UpdateActionActivity` (`ViewController.cs:248`). No runtime test (MDI uses a new frame per view).

## 6. README claims

- Plain Controller in every frame, NestedFrameTemplate as `ITemplateToolbarProvider`: true (Q2 citations).
- TemplateChanging-before-bind claim: true (Q2).
- Priority table keyed by controller type; "higher moves into … first": true — the client adaptivity sorts candidates by `b.adaptivePriority - a.adaptivePriority` (`Blazor/Scripts/toolbar/adaptive-container/state-calculator.ts:49-56`); model→item copy then `CustomizeControl` override order verified (`CustomizeActionControlController.cs:68-84` copies `IModelActionBlazor.AdaptivePriority` on `CustomBindActionControlToAction`, which fires during binding before `RaiseCustomizeControl`, `ActionControlsSiteController.cs:67-81`).
- **`IModelActionBlazor.AdaptivePriority` per action in Model.xafml / a `ModelNodesGeneratorUpdater`:** true — the interface exists with `DefaultValue(1000)` (`DevExpress.ExpressApp.Blazor/SystemModule/Module.cs:337-339`) and is read via `action.Model.GetValue<int>(...)` (`CustomizeActionControlController.cs:84`); `ModelNodesGeneratorUpdater<T>` exists (`DevExpress.ExpressApp/Model/ModelNodesGeneratorUpdater.cs:48-53`). VERIFIED at interface level.
- Limit 6, trap 1 (Active key in constructor activates before Frame): true (Q3 citations).
- Limit 6, trap 2: **partly false — see finding F1 below.**
- "Sample has no collections, nested-frame path verified in source only": true (`Sample.cs`).

## 7. Assumptions and their proofs

| Assumption | Proof |
|---|---|
| Plain controller created+activated in nested frames | Source: `XafApplication.cs:2378-2383`, `SharedControllersManager.cs:182-203`; **no runtime test** (no collections) |
| TemplateChanging after registration, before bind | Source: `Frame.cs:402-417`, `ActionControlsSiteController.cs:61-81`, `ListPropertyEditor.cs:162-163`; no runtime test for nested frames |
| Single activation; Active key in `OnFrameAssigned` safe | Source: `Controller.cs:66-77,93-104`, `BoolList.cs:124-199`, `Frame.cs:306-328`; runtime: app starts in 5 modes (implementer's claim, not re-run) |
| `CustomizeControl` value wins over model | Source: `ActionControlsSiteController.cs:67-81` + `CustomizeActionControlController.cs:68-84`; runtime: 800px screenshots (implementer's claim) |
| `ObjectChanged` handler safe during close | Source ordering (Q4); no runtime test |
| Same-frame view change re-runs `OnActivated` | Source: `Frame.cs:440-483`, `ViewController.cs:313-337`; no runtime test |
| SimpleAction `TargetViewType=ListView` hides Duplicate in the before state | Source: `ActionBase.cs:747`, `ViewController.cs:248`; runtime: only the dropdown route is smoke-checked |
| "Build 0 warnings", "smoke passes 14 checks in 5 modes" | **No test exists in this review** — review-only constraint; I did not build or run. Check count is consistent: 4 toolbar + 10 dropdown = 14 |

## Findings

**F1 — SHOULD-FIX — VERIFIED.** `README.md` limit 6, second bullet, and the comment at `XafToolbar.Blazor.Server/Controllers/ToolbarAdaptivityController.cs:70-73`: *"It activates while the Frame is still registering controllers, so `Frame.Controllers` can be incomplete in `OnActivated`."* The first clause is true, the second is false for the normal path: `Frame.Initialize` adds **all** controllers to the `controllers` dictionary *before* the `RegisterController` loop (`Frame.cs:288-296`), so `Frame.Controllers` is complete in every `OnActivated` during frame creation (and each late public `RegisterController` does `TryAdd` before `SetFrame`, `Frame.cs:308-310`). `Frame.Controllers` can only be incomplete for controllers registered later, one at a time. Concrete input that goes wrong: none behaviorally — the code subscribes in both `OnActivated` and `TemplateChanging`, so it is correct either way; the wrong claim could mislead a reader into thinking `OnActivated` enumeration is unsafe. Fix: reword the bullet to "a controller registered late (public `Frame.RegisterController`) can see an incomplete `Frame.Controllers` in `OnActivated`" or drop it.

No other findings: the four fixes (plain-Controller + `OnFrameAssigned`/`TemplateChanging`, `ObjectChanged` recompute, `Dictionary<Type,int>` priority lookup, `ListViewOnly`) are all correct against the 26.1.7 sources, and the README's other new claims check out.

BLOCKING: 0, SHOULD-FIX: 1, ACCEPTED-RISK: 0
exit code 0, 8.7 minutes, run dir C:\Users\marti\AppData\Local\Temp\vibe-runs\round-1-implementation-out-20261203-210245
