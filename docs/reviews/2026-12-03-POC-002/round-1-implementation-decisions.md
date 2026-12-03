# POC-002 implementation round 1: decisions

Reviewer: Mistral Vibe. 8.7 min. Result: BLOCKING 0, SHOULD-FIX 1, ACCEPTED-RISK 0.

| # | Finding | Decision | Evidence |
|---|---|---|---|
| F1 | README limit 6 and the controller comment claimed `Frame.Controllers` can be incomplete in `OnActivated`; `Frame.Initialize` adds all controllers before the `RegisterController` loop | Taken: comment and README reworded. Code unchanged: `OnActivated` subscribes, and `TemplateChanging` re-subscribes for a controller registered later | Reproduced in source: `Frame.cs:288-296` |

Residual assumptions (no runtime test, source-verified only):
- the nested-frame path, because Sample has no collections;
- `ObjectChanged` safety during view close;
- a same-frame view-type change re-running `OnActivated`.
