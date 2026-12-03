# POC-001 round 1 (implementation): decisions

- **Reviewer:**
  - Mistral Vibe; the export names no active model (catalog default `mistral-large-4-0`);
  - session `93df6e54-2ff4-2ac4-29ac-466fa995c0a9`.
- **Run:**
  - wall time 16.1 minutes, 74 steps, one run;
  - 5,443,936 input tokens (5,304,320 cached), 39,294 output tokens;
  - cost not priced by the tool.
- **Counts:** BLOCKING 0, SHOULD-FIX 1, ACCEPTED-RISK 1. There were no earlier rounds.

| Finding | Decision | Reasoning | Where |
|---|---|---|---|
| F1: commands call `ObjectSpace.CommitChanges()`, which also saves unsaved DetailView edits | TAKEN-DIFFERENTLY | Verified in `BaseObjectSpace.cs:389-405`: the commit is ObjectSpace-wide. Fix: commit in a ListView only; in a DetailView the change joins the pending edit and is saved or cancelled with it. Simpler than snapshotting `ModifiedObjects` or a separate ObjectSpace. Pinned by a smoke check: Save stays enabled after Status > Put on hold in a DetailView. | `SampleCommandsController.CommitInListView`; `tools/ToolbarSmoke.cs` "DetailView: Status > Put on hold leaves the change unsaved" |
| F2: DetailView item hiding has no runtime test | TAKEN | Source-verified by both sides (`DetailView.cs:245`). Smoke now opens Sample 03 (Closed), checks the items, clicks Next to Sample 04 (Draft) and re-checks. Passes. | `tools/ToolbarSmoke.cs` "DetailView after Next" |

Answers to questions 2, 3, 5 and 7 found no defect and confirm the event-order and README claims with file:line.
Remaining source-only assumption: the before-state enum `TargetObjectsCriteria` round-trip (Q5), which the reviewer
traced through `EnumProcessingHelper` and `RegisterUsedEnumerations`.
