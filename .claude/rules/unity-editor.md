---
paths:
  - "Assets/**/Editor/**/*.cs"
---

Editor code stays in an Editor assembly or behind `#if UNITY_EDITOR`. Tools that change assets
support Undo and refuse to run in Play Mode.
