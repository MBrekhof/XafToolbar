namespace XafToolbar.Module;

public enum ToolbarAdaptivityMode {
    // DxToolbar adaptivity switched off: the toolbar overflows (the "before" state).
    Off,
    // What XAF 26.1 does out of the box: DxToolbar's own defaults (collapse to icons, hide into "...").
    Default,
    // Part B: adaptivity settings + per-action AdaptivePriority from ToolbarAdaptivityController.
    Tuned,
}

// The before/after switch, read once from appsettings.json ("ToolbarDemo" section) in Startup.
// ponytail: static because the switch is app-wide and read before any controller exists; restart the app to flip it.
public static class ToolbarDemoOptions {
    // Part A: one SingleChoiceAction dropdown per controller instead of one SimpleAction per command.
    public static bool UseDropdowns { get; set; }
    // Part B.
    public static ToolbarAdaptivityMode Adaptivity { get; set; } = ToolbarAdaptivityMode.Default;
}
