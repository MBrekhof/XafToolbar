using DevExpress.ExpressApp;
using DevExpress.Data.Filtering;
using DevExpress.Persistent.Base;
using DevExpress.ExpressApp.Updating;
using DevExpress.ExpressApp.EF;
using DevExpress.Persistent.BaseImpl.EF;
using Microsoft.Extensions.DependencyInjection;
using XafToolbar.Module.BusinessObjects;

namespace XafToolbar.Module.DatabaseUpdate;

// For more typical usage scenarios, be sure to check out https://docs.devexpress.com/eXpressAppFramework/DevExpress.ExpressApp.Updating.ModuleUpdater
public class Updater : ModuleUpdater {
    public Updater(IObjectSpace objectSpace, Version currentDBVersion) :
        base(objectSpace, currentDBVersion) {
    }
    public override void UpdateDatabaseAfterUpdateSchema() {
        base.UpdateDatabaseAfterUpdateSchema();
        if(ObjectSpace.GetObjectsCount(typeof(Sample), null) > 0) {
            return;
        }
        var statuses = Enum.GetValues<SampleStatus>();
        for(int i = 1; i <= 20; i++) {
            var sample = ObjectSpace.CreateObject<Sample>();
            sample.Name = $"Sample {i:00}";
            sample.Status = statuses[i % statuses.Length];
            sample.Date = new DateTime(2026, 1, 1).AddDays(i * 7);
        }
        ObjectSpace.CommitChanges();
    }
    public override void UpdateDatabaseBeforeUpdateSchema() {
        base.UpdateDatabaseBeforeUpdateSchema();
    }
}
