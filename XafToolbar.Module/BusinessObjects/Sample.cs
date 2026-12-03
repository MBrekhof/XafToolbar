using System.ComponentModel;
using DevExpress.Persistent.Base;
using DevExpress.Persistent.BaseImpl.EF;

namespace XafToolbar.Module.BusinessObjects;

public enum SampleStatus { Draft, Active, OnHold, Closed }

[DefaultClassOptions]
[DefaultProperty(nameof(Name))]
public class Sample : BaseObject {
    public virtual string Name { get; set; } = string.Empty;
    public virtual SampleStatus Status { get; set; }
    public virtual DateTime Date { get; set; }
}
