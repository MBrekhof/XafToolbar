#:package Microsoft.Playwright@1.65.1
#:property PublishAot=false
// Toolbar smoke check against a running app (http://127.0.0.1:5199). Not part of the solution: a .NET 10+ file-based app.
//   dotnet run tools/ToolbarSmoke.cs -- <label> --expect-fit|--expect-overflow [--dropdowns]
// Screenshots go to docs/screenshots/<label>-<view>-<width>.png. Exit code = number of failed checks.
using Microsoft.Playwright;

var label = args[0];
bool expectFit = args.Contains("--expect-fit"), expectOverflow = args.Contains("--expect-overflow"), dropdowns = args.Contains("--dropdowns");
const string BaseUrl = "http://127.0.0.1:5199";
var shots = Path.Combine(Directory.GetCurrentDirectory(), "docs", "screenshots");
Directory.CreateDirectory(shots);
int failures = 0;
void Check(bool ok, string what) {
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} [{label}] {what}");
    if(!ok) failures++;
}

using var playwright = await Playwright.CreateAsync();
await using var browser = await playwright.Chromium.LaunchAsync();

foreach(var width in new[] { 1280, 800 }) {
    var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = 800 } });
    page.SetDefaultNavigationTimeout(10000);
    await page.GotoAsync($"{BaseUrl}/Sample_ListView", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
    await page.GetByRole(AriaRole.Gridcell, new() { Name = "Sample 01", Exact = true }).WaitForAsync(new() { Timeout = 30000 });
    await CheckToolbar(page, "list", width);

    // DetailView: same controllers, same toolbar treatment.
    await page.GetByRole(AriaRole.Gridcell, new() { Name = "Sample 01", Exact = true }).ClickAsync();
    await page.GetByRole(AriaRole.Tab, new() { Name = "Sample 01" }).WaitForAsync();
    await CheckToolbar(page, "detail", width);
    await page.CloseAsync();
}

if(dropdowns) {
    var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } });
    await page.GotoAsync($"{BaseUrl}/Sample_ListView", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
    await page.GetByRole(AriaRole.Gridcell, new() { Name = "Sample 01", Exact = true }).WaitForAsync(new() { Timeout = 30000 });

    var closed = await StatusItemsFor(page, "Sample 03");      // seeded as Closed
    Check(closed.Contains("Reopen") && !closed.Contains("Close"), $"Closed row: Status items = {string.Join(", ", closed)}");
    var active = await StatusItemsFor(page, "Sample 01");      // seeded as Active
    Check(active.Contains("Close") && !active.Contains("Reopen"), $"Active row: Status items = {string.Join(", ", active)}");

    // Execute one item: Put on hold on Sample 01, then the row must say On hold. Activate puts it back.
    await RunStatusItem(page, "Sample 01", "Put on hold");
    await page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Sample 01" }).GetByText("On hold").WaitForAsync(new() { Timeout = 5000 });
    Check(true, "Status > Put on hold changed the row");
    await RunStatusItem(page, "Sample 01", "Activate");
    await page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Sample 01" }).GetByText("Active").WaitForAsync(new() { Timeout = 5000 });
    Check(true, "Status > Activate restored the row");
    var listTools = await OpenItems(page, "Tools");   // Sample 01 is still selected
    Check(listTools.Contains("Duplicate"), $"ListView: Tools items = {string.Join(", ", listTools)}");

    // DetailView: item visibility follows record navigation (DetailView raises SelectionChanged on CurrentObject change).
    await page.GetByRole(AriaRole.Gridcell, new() { Name = "Sample 03", Exact = true }).ClickAsync();
    await page.GetByRole(AriaRole.Tab, new() { Name = "Sample 03" }).WaitForAsync();
    var detailClosed = await OpenStatusItems(page);
    Check(detailClosed.Contains("Reopen") && !detailClosed.Contains("Close"), $"DetailView, Closed record: Status items = {string.Join(", ", detailClosed)}");
    await page.GetByRole(AriaRole.Button, new() { Name = "Next" }).First.ClickAsync();
    await page.GetByRole(AriaRole.Tab, new() { Name = "Sample 04" }).WaitForAsync();   // seeded as Draft
    var detailDraft = await OpenStatusItems(page);
    Check(detailDraft.Contains("Close") && !detailDraft.Contains("Reopen"), $"DetailView after Next, Draft record: Status items = {string.Join(", ", detailDraft)}");
    var detailTools = await OpenItems(page, "Tools");
    Check(!detailTools.Contains("Duplicate"), $"DetailView: Tools items = {string.Join(", ", detailTools)} (Duplicate is ListView-only)");

    // DetailView: a command must not commit the ObjectSpace (that would save the user's unsaved edits too).
    await page.GetByRole(AriaRole.Button, new() { Name = "Status", Exact = true }).ClickAsync();
    await page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Put on hold", Exact = true }).ClickAsync();
    await page.WaitForTimeoutAsync(500);
    Check(await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).IsEnabledAsync(),
        "DetailView: Status > Put on hold leaves the change unsaved (Save enabled)");

    // DetailView: editing Status in the editor (no selection change) must refresh Close/Reopen (ObjectSpace.ObjectChanged).
    await page.GetByLabel("Status", new() { Exact = true }).ClickAsync();
    await page.GetByRole(AriaRole.Option, new() { Name = "Closed", Exact = true }).ClickAsync();
    await page.WaitForTimeoutAsync(500);
    var edited = await OpenStatusItems(page);
    Check(edited.Contains("Reopen") && !edited.Contains("Close"), $"DetailView after editing Status to Closed: Status items = {string.Join(", ", edited)}");
}

Console.WriteLine($"[{label}] {failures} failure(s)");
return failures;

async Task CheckToolbar(IPage page, string view, int width) {
    var toolbar = page.Locator(".main-toolbar .dxbl-toolbar.dxbl-loaded").Last;
    await toolbar.WaitForAsync();
    await page.WaitForTimeoutAsync(1000); // DxToolbar measures and re-lays out after first render
    var m = await toolbar.EvaluateAsync<double[]>(
        "t => [t.getBoundingClientRect().right, document.documentElement.clientWidth, t.scrollWidth, t.clientWidth]");
    bool fits = m[0] <= m[1] + 1 && m[2] <= m[3] + 1;
    Console.WriteLine($"     [{label}] {view} {width}px: toolbar right {m[0]:0} / viewport {m[1]:0}, scroll {m[2]:0} / client {m[3]:0}");
    await page.ScreenshotAsync(new() { Path = Path.Combine(shots, $"{label}-{view}-{width}.png"), Animations = ScreenshotAnimations.Disabled });
    if(expectFit) Check(fits, $"{view} toolbar fits at {width}px");
    if(expectOverflow && width == 1280) Check(!fits, $"{view} toolbar overflows at {width}px (before state)");
}

async Task SelectOnly(IPage page, string rowName) {
    while(await page.Locator(".dxbl-grid-selected-row").CountAsync() > 0) {
        await page.Locator(".dxbl-grid-selected-row td").First.ClickAsync(); // selection-checkbox cell
        await page.WaitForTimeoutAsync(200);
    }
    await page.GetByRole(AriaRole.Row).Filter(new() { HasText = rowName }).GetByRole(AriaRole.Checkbox).ClickAsync();
    await page.WaitForTimeoutAsync(300);
}

async Task<List<string>> StatusItemsFor(IPage page, string rowName) {
    await SelectOnly(page, rowName);
    return await OpenStatusItems(page);
}

Task<List<string>> OpenStatusItems(IPage page) => OpenItems(page, "Status");

async Task<List<string>> OpenItems(IPage page, string dropdown) {
    await page.GetByRole(AriaRole.Button, new() { Name = dropdown, Exact = true }).ClickAsync();
    var items = page.GetByRole(AriaRole.Menuitemcheckbox);
    await items.First.WaitForAsync();
    var texts = (await items.AllInnerTextsAsync()).Select(t => t.Trim()).ToList();
    // Close with an outside click. Escape works in a browser but makes XAF's main.js throw on keyup
    // (isVisible: null classList), which leaves the menu open now and then.
    await page.GetByRole(AriaRole.Heading, new() { Level = 1 }).First.ClickAsync();
    await items.First.WaitForAsync(new() { State = WaitForSelectorState.Hidden, Timeout = 3000 });
    return texts;
}

async Task RunStatusItem(IPage page, string rowName, string item) {
    await SelectOnly(page, rowName);
    await page.GetByRole(AriaRole.Button, new() { Name = "Status", Exact = true }).ClickAsync();
    await page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = item, Exact = true }).ClickAsync();
}
