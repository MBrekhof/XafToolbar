# POC-002 implementation review, round 1

REVIEW ONLY. Make no file changes, run no state-changing git, start no processes or builds. Never open
`appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The uncommitted working tree of `C:\Projects\XafToolbar` on top of commit 3cd8fe4. The diff is in
`docs/reviews/2026-12-03-POC-002/round-1-implementation.diff`; read it first, then read the full files.

Key files:
- `XafToolbar.Blazor.Server/Controllers/ToolbarAdaptivityController.cs`
- `XafToolbar.Module/Controllers/SampleCommandsController.cs`
- `XafToolbar.Module/Controllers/SampleControllers.cs`
- `tools/ToolbarSmoke.cs`
- `README.md`

DevExpress 26.1.7 sources:
- XAF: `C:\Program Files\DevExpress 26.1\Components\Sources\DevExpress.ExpressApp\`
- DxToolbar: `C:\Program Files\DevExpress 26.1\Components\Sources\Blazor\DevExpress.Blazor\`

## The change

An external read of the PoC raised four issues. This change addresses them:

1. **Nested ListViews were not covered.** `ToolbarAdaptivityController` was a `WindowController`, so nested ListView
   toolbars were skipped. It is now a plain `Controller`. Two consequences, both handled:
   - The `Active` key moved from the constructor to `OnFrameAssigned`. A plain Controller's empty Active list
     activated it with `Frame == null`; this was reproduced as a startup NullReferenceException.
   - Actions are collected on `Frame.TemplateChanging`, not in `OnActivated`. Plain controllers activate during
     `Frame.RegisterController`, so `Frame.Controllers` may be incomplete in `OnActivated`.
2. **Dropdown items went stale in a DetailView.** Editing Status in the editor didn't refresh them.
   `SampleCommandsController` now also subscribes to `ObjectSpace.ObjectChanged` and recomputes when the changed
   object is selected. A negative check confirmed the smoke check fails without the subscription.
3. **The priority lookup parsed the action-id prefix.** It now looks up `action.Controller.GetType()` in a
   `Dictionary<Type,int>`.
4. **Duplicate in a DetailView left its copies unsaved.** It is now `ListViewOnly`: `TargetViewType = ListView` for
   the SimpleAction, and `item.Active["ListViewOnly"]` for the dropdown item.

Runtime status: build 0 warnings. The smoke passes in all five modes (after: 14 checks), including:
- the DetailView Status-editor check;
- Duplicate absent from the DetailView Tools items.

The nested-frame path is not runtime-tested, because Sample has no collections.

## Earlier rounds

None for POC-002. For context, POC-001 round 1 is in `docs/reviews/2026-12-03-POC-001/` (out and decisions). Its F1
fix (`CommitInListView`) is unchanged.

## Assumption register

None for this repo.

## Accepted for now, do not report (unless this change makes one worse; then say how)

- Static `ToolbarDemoOptions` (POC-001).
- Export commands only report the size of the generated text (POC-001).
- `ObjectChanged` recomputes on any property change of a selected object, without filtering on the criteria's
  properties. This is documented in a code comment.
- The smoke script mutates the dev SQLite database.

## Scope

Correctness of the four fixes against the 26.1 sources, and whether the README's new claims are true. Not wanted:
style, naming, features deferred to later cards.

## Questions

1. For each finding of earlier rounds: FIXED / NOT FIXED / OBSOLETE, with evidence. For POC-002 there are none; check
   that POC-001 F1 (`CommitInListView`) and F2 still hold after this change.
2. Plain `Controller` in a nested frame (`XafApplication.CreateNestedFrame`), and in a Blazor list property editor
   (`ListPropertyEditor` / `ComboBoxListPropertyEditor`):
   - Is `Frame.TemplateChanging` raised after all controllers are registered and before `ActionControlsSiteController`
     binds?
   - Is `ConfigureToolbar` reached for the `NestedFrameTemplate`?
   - Cite file:line.
3. In a Window, is a plain Controller's `OnFrameAssigned` → `Active` key → `Frame` key sequence safe? Can the
   controller activate twice, or activate after `TemplateChanging` already fired, so that `CustomizeControl` is missed?
4. Can `ObjectSpace.ObjectChanged` fire with `View.SelectedObjects` unavailable or disposed during
   `OnDeactivated`/view close, so that the handler throws?
5. Does `item.Active["ListViewOnly"]`, set in `OnActivated`, hold when the same controller instance is reused for a
   different view type in the same frame?
6. Is any claim in README.md false? In particular check:
   - the `ModelNodesGeneratorUpdater` route for `AdaptivePriority`;
   - the two plain-Controller traps in limit 6.
7. Every ASSUMPTION the design depends on: name the test that proves it, or say none exists.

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
