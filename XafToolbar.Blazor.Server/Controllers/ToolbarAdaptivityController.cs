using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Actions;
using DevExpress.ExpressApp.Blazor.Components.Models;
using DevExpress.ExpressApp.Blazor.Templates;
using DevExpress.ExpressApp.Blazor.Templates.ActionControls;
using XafToolbar.Module;

namespace XafToolbar.Blazor.Server.Controllers;

// Part B: DxToolbar adaptivity for every XAF view toolbar, in one place. ToolbarDemo:Adaptivity picks the mode:
//   Tuned   = adaptivity on, AdaptivityMinRootItemCount set, AdaptivePriority per action group.
//   Off     = adaptivity off on purpose, to show the overflowing "before" toolbar.
//   Default = controller inactive; XAF 26.1 out of the box (DxToolbar defaults are already adaptive, see below).
//
// Checked against DevExpress 26.1.7 (installed sources, Components\Sources\DevExpress.ExpressApp\DevExpress.ExpressApp.Blazor):
//   - Templates\ITemplateToolbarProvider.cs: ITemplateToolbarProvider.Toolbar is a DxToolbarAdapter
//     (namespace DevExpress.ExpressApp.Blazor.Templates.Toolbar.ActionControls). DetailFormTemplate, NestedFrameTemplate,
//     PopupWindowTemplate and ApplicationWindowTemplate implement it; the last one has Toolbar == null in TabbedMDI.
//   - DxToolbarAdapter.ToolbarModel is a DxToolbarModel (Components\Models) with AdaptivityAutoHideRootItems,
//     AdaptivityAutoCollapseItemsToIcons and AdaptivityMinRootItemCount.
//   - Toolbar action controls are DxToolbarItemSimpleActionControl / DxToolbarItemSingleChoiceActionControl / ...,
//     all DxActionItemActionControlBase<DxToolbarItemModel> (Templates\ActionControls); DxToolbarItemModel.AdaptivePriority.
//   - ActionControlsSiteController.SetupActionControlsSite binds controls first (CustomizeActionControlController copies the
//     model's IModelActionBlazor.AdaptivePriority, default 1000, onto the item), then raises action.CustomizeControl with
//     the action control as e.Control. So a value set in CustomizeControl wins over the model value.
//   - DxToolbar's own defaults (DevExpress.Blazor 26.1 DxToolbar.razor.cs): AdaptivityAutoHideRootItems = true,
//     AdaptivityAutoCollapseItemsToIcons = true, AdaptivityMinRootItemCount = 0.
// ponytail: WindowController per the brief; nested frames (a DetailView's collection ListViews) are not Windows, so
// derive from Controller instead if their toolbars need the same treatment.
public sealed class ToolbarAdaptivityController : WindowController {
    // Higher AdaptivePriority = moves into the "..." menu first (DxToolbarItemBase.AdaptivePriority docs).
    // Every action not listed keeps XAF's model default, 1000. Keys are the group ids of the Sample controllers:
    // the dropdown action's id in Part A, the prefix of each SimpleAction id ("SampleExport.Csv") in the before state.
    private static readonly Dictionary<string, int> PriorityByGroup = new() {
        ["SampleStatus"] = 0,      // stays on the toolbar longest
        ["SampleDates"] = 1500,
        ["SampleTools"] = 2000,
        ["SampleExport"] = 3000,   // first into "..."
    };
    private const int MinRootItemCount = 2;

    private readonly List<ActionBase> customizedActions = new();

    private static ToolbarAdaptivityMode Mode => ToolbarDemoOptions.Adaptivity;

    public ToolbarAdaptivityController() {
        // Default = leave XAF/DxToolbar alone, so the controller does nothing.
        Active["ToolbarDemo:Adaptivity"] = Mode != ToolbarAdaptivityMode.Default;
    }

    protected override void OnActivated() {
        base.OnActivated();
        Frame.TemplateChanged += Frame_TemplateChanged;
        foreach(var action in Frame.Controllers.Values.SelectMany(c => c.Actions.Cast<ActionBase>())) {
            if(Mode == ToolbarAdaptivityMode.Tuned && TryGetPriority(action.Id, out _)) {
                action.CustomizeControl += Action_CustomizeControl;
                customizedActions.Add(action);
            }
        }
        ConfigureToolbar();
    }

    protected override void OnDeactivated() {
        Frame.TemplateChanged -= Frame_TemplateChanged;
        foreach(var action in customizedActions) {
            action.CustomizeControl -= Action_CustomizeControl;
        }
        customizedActions.Clear();
        base.OnDeactivated();
    }

    private void Frame_TemplateChanged(object sender, EventArgs e) => ConfigureToolbar();

    private void ConfigureToolbar() {
        if(Frame.Template is ITemplateToolbarProvider { Toolbar: { } toolbar }) {
            bool tuned = Mode == ToolbarAdaptivityMode.Tuned;  // Off = the overflowing "before" state
            var model = toolbar.ToolbarModel;
            model.AdaptivityAutoHideRootItems = tuned;          // move root items into "..." one by one
            model.AdaptivityAutoCollapseItemsToIcons = tuned;   // first drop captions of items that have an icon
            model.AdaptivityMinRootItemCount = MinRootItemCount; // never hide below this many root items
        }
    }

    private void Action_CustomizeControl(object sender, CustomizeControlEventArgs e) {
        // Only toolbar items; the same action also gets a context-menu control, which has no AdaptivePriority.
        if(e.Control is DxActionItemActionControlBase<DxToolbarItemModel> toolbarItem
            && TryGetPriority(((ActionBase)sender).Id, out int priority)) {
            toolbarItem.Model.AdaptivePriority = priority;
        }
    }

    private static bool TryGetPriority(string actionId, out int priority) {
        int dot = actionId.IndexOf('.');
        return PriorityByGroup.TryGetValue(dot < 0 ? actionId : actionId[..dot], out priority);
    }
}
