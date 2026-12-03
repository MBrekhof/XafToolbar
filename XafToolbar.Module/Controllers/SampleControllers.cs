using System.Text.Json;
using System.Xml.Linq;
using DevExpress.Data.Filtering;
using DevExpress.Persistent.Base;
using XafToolbar.Module.BusinessObjects;

namespace XafToolbar.Module.Controllers;

// Four controllers, 13 commands. Before state: 13 SimpleActions. Part A: 4 dropdowns.
// Group ids ("SampleStatus", ...) are also the keys Part B's ToolbarAdaptivityController uses for AdaptivePriority.

public class SampleStatusController : SampleCommandsController {
    private const string Activate = nameof(Activate), PutOnHold = nameof(PutOnHold), Close = nameof(Close), Reopen = nameof(Reopen);

    public SampleStatusController() : base("SampleStatus", "Status", PredefinedCategory.View, "Action_Change_State",
        new(Activate, "Activate", "State_Task_InProgress"),
        new(PutOnHold, "Put on hold", "State_Task_Deferred"),
        // Close is hidden once any selected record is closed; Reopen only shows when all are closed.
        new(Close, "Close", "State_Task_Completed", new BinaryOperator(nameof(Sample.Status), SampleStatus.Closed, BinaryOperatorType.NotEqual)),
        new(Reopen, "Reopen", "Action_Reload", new BinaryOperator(nameof(Sample.Status), SampleStatus.Closed))) { }

    protected override void Execute(string commandId, IReadOnlyList<Sample> samples) {
        SampleStatus newStatus = commandId switch {
            Activate => SampleStatus.Active,
            PutOnHold => SampleStatus.OnHold,
            Close => SampleStatus.Closed,
            Reopen => SampleStatus.Draft,
            _ => throw new ArgumentOutOfRangeException(nameof(commandId), commandId, null),
        };
        foreach(var sample in samples) {
            sample.Status = newStatus;
        }
        CommitInListView();
        ShowMessage($"{samples.Count} record(s) set to {newStatus}.");
    }
}

public class SampleDatesController : SampleCommandsController {
    private const string SetToday = nameof(SetToday), WeekForward = nameof(WeekForward), WeekBack = nameof(WeekBack);

    public SampleDatesController() : base("SampleDates", "Date", PredefinedCategory.Unspecified, "BO_Scheduler",
        new(SetToday, "Set date to today", "BO_Scheduler"),
        new(WeekForward, "Move date +1 week", "Action_Navigation_Chevron_Right"),
        new(WeekBack, "Move date -1 week", "Action_Navigation_Chevron_Left")) { }

    protected override void Execute(string commandId, IReadOnlyList<Sample> samples) {
        foreach(var sample in samples) {
            sample.Date = commandId switch {
                SetToday => DateTime.Today,
                WeekForward => sample.Date.AddDays(7),
                WeekBack => sample.Date.AddDays(-7),
                _ => throw new ArgumentOutOfRangeException(nameof(commandId), commandId, null),
            };
        }
        CommitInListView();
        ShowMessage($"Date changed on {samples.Count} record(s).");
    }
}

public class SampleToolsController : SampleCommandsController {
    private const string Duplicate = nameof(Duplicate), Validate = nameof(Validate), Normalize = nameof(Normalize);

    public SampleToolsController() : base("SampleTools", "Tools", PredefinedCategory.Tools, "Action_SimpleAction",
        // ListView only: in a DetailView the copies would wait for Save (CommitInListView), which nobody expects.
        new(Duplicate, "Duplicate", "Action_CloneMerge_Clone_Object", ListViewOnly: true),
        new(Validate, "Check names", "Action_Validation_Validate"),
        new(Normalize, "Normalize names", "Action_Edit")) { }

    protected override void Execute(string commandId, IReadOnlyList<Sample> samples) {
        switch(commandId) {
            case Duplicate:
                foreach(var sample in samples) {
                    var copy = ObjectSpace.CreateObject<Sample>();
                    copy.Name = sample.Name + " (copy)";
                    copy.Status = SampleStatus.Draft;
                    copy.Date = sample.Date;
                }
                CommitInListView();
                ShowMessage($"Duplicated {samples.Count} record(s).");
                break;
            case Validate:
                int blank = samples.Count(s => string.IsNullOrWhiteSpace(s.Name));
                ShowMessage(blank == 0 ? "All names are filled in." : $"{blank} record(s) have no name.");
                break;
            case Normalize:
                foreach(var sample in samples) {
                    sample.Name = sample.Name.Trim();
                }
                CommitInListView();
                ShowMessage($"Trimmed {samples.Count} name(s).");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(commandId), commandId, null);
        }
    }
}

public class SampleExportController : SampleCommandsController {
    private const string Csv = nameof(Csv), Json = nameof(Json), Xml = nameof(Xml);

    public SampleExportController() : base("SampleExport", "Export", PredefinedCategory.Export, "Action_Export",
        new(Csv, "Export to CSV", "Action_Export_ToCSV"),
        new(Json, "Export to JSON", "Action_Export_ToText"),
        new(Xml, "Export to XML", "Action_Export_ToXML")) { }

    // ponytail: builds the text and reports its size; a real download needs a Blazor-side file service.
    protected override void Execute(string commandId, IReadOnlyList<Sample> samples) {
        var rows = samples.Select(s => new { s.Name, Status = s.Status.ToString(), Date = s.Date.ToString("yyyy-MM-dd") }).ToList();
        string text = commandId switch {
            Csv => string.Join("\n", rows.Select(r => $"\"{r.Name.Replace("\"", "\"\"")}\",{r.Status},{r.Date}")),
            Json => JsonSerializer.Serialize(rows),
            Xml => new XElement("Samples", rows.Select(r => new XElement("Sample",
                new XAttribute("Name", r.Name), new XAttribute("Status", r.Status), new XAttribute("Date", r.Date)))).ToString(),
            _ => throw new ArgumentOutOfRangeException(nameof(commandId), commandId, null),
        };
        ShowMessage($"{commandId}: {rows.Count} record(s), {text.Length} characters.");
    }
}
