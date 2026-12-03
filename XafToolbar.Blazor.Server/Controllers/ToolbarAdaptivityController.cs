using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Actions;
using DevExpress.ExpressApp.Blazor.Components.Models;
using DevExpress.ExpressApp.Blazor.Templates;
using DevExpress.ExpressApp.Blazor.Templates.ActionControls;
using XafToolbar.Module;
using XafToolbar.Module.Controllers;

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
//   - NestedFrameTemplate implements ITemplateToolbarProvider as well. A plain Controller (not a WindowController) is
//     created for nested frames too (XafApplication.CreateNestedFrame), so a DetailView's collection ListViews get
//     the same toolbar treatment.
public sealed class ToolbarAdaptivityController : Controller {
    // Higher AdaptivePriority = moves into the "..." menu first (DxToolbarItemBase.AdaptivePriority docs).
    // Every action not listed keeps XAF's model default, 1000. Keyed by the controller that owns the action, so a
    // renamed action id cannot silently drop its priority (and typeof() breaks the build if a controller is renamed).
    // In a real app the model is the better home: IModelActionBlazor.AdaptivePriority per action in Model.xafml,
    // no code at all (see README, XAF API limits 2).
    private static readonly Dictionary<Type, int> PriorityByController = new() {
        [typeof(SampleStatusController)] = 0,      // stays on the toolbar longest
        [typeof(SampleDatesController)] = 1500,
        [typeof(SampleToolsController)] = 2000,
        [typeof(SampleExportController)] = 3000,   // first into "..."
    };
    private const int MinRootItemCount = 2;

    private readonly List<ActionBase> customizedActions = new();

    private static ToolbarAdaptivityMode Mode => ToolbarDemoOptions.Adaptivity;

    // Not in the constructor: a plain Controller's Active list starts empty, so setting a key to true there activates
    // it before it has a Frame (Controller.cs activeList_ResultValueChanged). Frame.RegisterController calls SetFrame
    // (-> OnFrameAssigned) and then sets the "Frame" key.
    protected override void OnFrameAssigned() {
        base.OnFrameAssigned();
        // Default = leave XAF/DxToolbar alone, so the controller does nothing.
        Active["ToolbarDemo:Adaptivity"] = Mode != ToolbarAdaptivityMode.Default;
    }

    protected override void OnActivated() {
        base.OnActivated();
        Frame.TemplateChanging += Frame_TemplateChanging;
        Frame.TemplateChanged += Frame_TemplateChanged;
        SubscribeToActions();
        ConfigureToolbar();
    }

    protected override void OnDeactivated() {
        Frame.TemplateChanging -= Frame_TemplateChanging;
        Frame.TemplateChanged -= Frame_TemplateChanged;
        UnsubscribeFromActions();
        base.OnDeactivated();
    }

    // Frame.Initialize adds all controllers to Frame.Controllers before registering any, so OnActivated sees them all.
    // A controller registered later through the public Frame.RegisterController would be missed; TemplateChanging
    // fires before ActionControlsSiteController binds the toolbar in TemplateChanged (Frame.SetTemplate), so the
    // subscriptions are redone there to pick it up.
    private void Frame_TemplateChanging(object sender, EventArgs e) => SubscribeToActions();

    private void Frame_TemplateChanged(object sender, EventArgs e) => ConfigureToolbar();

    private void SubscribeToActions() {
        UnsubscribeFromActions();
        if(Mode != ToolbarAdaptivityMode.Tuned) {
            return;
        }
        foreach(var action in Frame.Controllers.Values.SelectMany(c => c.Actions.Cast<ActionBase>())) {
            if(TryGetPriority(action, out _)) {
                action.CustomizeControl += Action_CustomizeControl;
                customizedActions.Add(action);
            }
        }
    }

    private void UnsubscribeFromActions() {
        foreach(var action in customizedActions) {
            action.CustomizeControl -= Action_CustomizeControl;
        }
        customizedActions.Clear();
    }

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
            && TryGetPriority((ActionBase)sender, out int priority)) {
            toolbarItem.Model.AdaptivePriority = priority;
        }
    }

    private static bool TryGetPriority(ActionBase action, out int priority) {
        priority = 0;
        return action.Controller != null && PriorityByController.TryGetValue(action.Controller.GetType(), out priority);
    }
}
