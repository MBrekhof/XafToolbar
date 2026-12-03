using System.Collections;
using DevExpress.Data.Filtering;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Actions;
using DevExpress.Persistent.Base;
using XafToolbar.Module.BusinessObjects;

namespace XafToolbar.Module.Controllers;

// One group of related commands on Sample.
//   Before state (ToolbarDemo:UseDropdowns = false): one SimpleAction per command -> the toolbar overflows.
//   Part A       (ToolbarDemo:UseDropdowns = true):  one SingleChoiceAction dropdown per group.
// Either way every command ends in the subclass's Execute(commandId, ...) switch, so the logic is written once.
public abstract class SampleCommandsController : ObjectViewController<ObjectView, Sample> {
    // Criteria (optional): the command only applies when every selected object fits it.
    // ListViewOnly: the command is offered in ListViews only (e.g. it creates objects that must be saved right away).
    protected sealed record Command(string Id, string Caption, string ImageName, CriteriaOperator Criteria = null, bool ListViewOnly = false);

    private readonly Command[] commands;
    private readonly SingleChoiceAction dropdown;

    protected SampleCommandsController(string groupId, string groupCaption, PredefinedCategory category, string groupImageName, params Command[] commands) {
        this.commands = commands;
        if(ToolbarDemoOptions.UseDropdowns) {
            dropdown = new SingleChoiceAction(this, groupId, category) {
                Caption = groupCaption,
                ImageName = groupImageName,
                ItemType = SingleChoiceActionItemType.ItemIsOperation,
                ShowItemsOnClick = true,
                SelectionDependencyType = SelectionDependencyType.RequireMultipleObjects,
            };
            foreach(var command in commands) {
                dropdown.Items.Add(new ChoiceActionItem(command.Id, command.Caption, null) { ImageName = command.ImageName });
            }
            dropdown.Execute += (_, e) => Run(e.SelectedChoiceActionItem.Id, e.SelectedObjects);
        }
        else {
            foreach(var command in commands) {
                var action = new SimpleAction(this, $"{groupId}.{command.Id}", category) {
                    Caption = command.Caption,
                    ImageName = command.ImageName,
                    SelectionDependencyType = SelectionDependencyType.RequireMultipleObjects,
                    // A SimpleAction has per-action criteria built in. A ChoiceActionItem has not: see UpdateItemVisibility.
                    TargetObjectsCriteria = command.Criteria?.ToString(),
                    TargetObjectsCriteriaMode = TargetObjectsCriteriaMode.TrueForAll,
                    TargetViewType = command.ListViewOnly ? ViewType.ListView : ViewType.Any,
                };
                action.Execute += (_, e) => Run(command.Id, e.SelectedObjects);
            }
        }
    }

    protected abstract void Execute(string commandId, IReadOnlyList<Sample> samples);

    // CommitChanges commits the whole ObjectSpace. In a DetailView that would also save the user's unsaved edits,
    // so there the command's change joins the pending edit and is saved (or cancelled) with it.
    protected void CommitInListView() {
        if(View is ListView) {
            ObjectSpace.CommitChanges();
        }
    }

    protected void ShowMessage(string text) =>
        Application.ShowViewStrategy.ShowMessage(text, InformationType.Success);

    protected override void OnActivated() {
        base.OnActivated();
        if(dropdown != null) {
            foreach(var command in commands.Where(c => c.ListViewOnly)) {
                dropdown.Items.FindItemByID(command.Id).Active["ListViewOnly"] = View is ListView;
            }
            View.SelectionChanged += View_SelectionChanged;
            ObjectSpace.ObjectChanged += ObjectSpace_ObjectChanged;
            UpdateItemVisibility();
        }
    }

    protected override void OnDeactivated() {
        if(dropdown != null) {
            View.SelectionChanged -= View_SelectionChanged;
            ObjectSpace.ObjectChanged -= ObjectSpace_ObjectChanged;
        }
        base.OnDeactivated();
    }

    private void View_SelectionChanged(object sender, EventArgs e) => UpdateItemVisibility();

    // A user editing Status in the DetailView changes what the criteria say without changing the selection.
    // ponytail: recomputes on any property change of a selected object; filter on the criteria's properties if
    // the criteria ever get expensive.
    private void ObjectSpace_ObjectChanged(object sender, ObjectChangedEventArgs e) {
        if(e.Object != null && View.SelectedObjects.Contains(e.Object)) {
            UpdateItemVisibility();
        }
    }

    private void Run(string commandId, IList selectedObjects) {
        Execute(commandId, selectedObjects.OfType<Sample>().ToList());
        UpdateItemVisibility();
    }

    // Part A, hiding one item while keeping the rest: ChoiceActionItem.Active is a BoolList like ActionBase.Active,
    // so one key per reason. The item disappears from the dropdown; the other items stay.
    private void UpdateItemVisibility() {
        if(dropdown == null) {
            return;
        }
        var selected = View.SelectedObjects.Cast<object>().ToList();
        foreach(var command in commands.Where(c => !ReferenceEquals(c.Criteria, null))) {
            bool fits = selected.Count > 0 && selected.All(o => ObjectSpace.IsObjectFitForCriteria(o, command.Criteria) == true);
            dropdown.Items.FindItemByID(command.Id).Active["FitsSelection"] = fits;
        }
    }
}
