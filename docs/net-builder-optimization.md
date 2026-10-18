# NetBuilder Performance Analysis & Optimization Plan

## 1. Problem Statement & Budget

- **Target Budget (docs/06-harness-engine.md §1 & M3-T1):** `< 20 ms` for a document with **50,000 pins** (~25,000 devices and 24,999 wires forming 24,999 independent two-pin nets).
- **Current Performance (Debug/Release on .NET 10):** `~320 – 370 ms` (approx. 16x over the 20 ms interactive budget).
- **Test Reference:** [`tests/Dcad.Engine.Tests/NetBuilderTests.cs`](file:///d:/PROJECT/dcad/tests/Dcad.Engine.Tests/NetBuilderTests.cs) (`Build_Handles50000PinsUnder20Milliseconds`).

---

## 2. Why This Budget Matters for Interactive CAD

While 350 ms for 50k elements is fast for batch/offline exports, it causes noticeable lag in an interactive CAD UI:
1. **Computed on Every Document Snapshot:** Per the core rule *"Derived data is computed, not stored"*, `NetBuilder.Build` runs after every user edit (dragging devices, drawing wires, undo/redo `Ctrl+Z`, toggling variants).
2. **60 FPS Responsiveness (16.6 ms frame budget):** A 350 ms block on the UI/background pipeline causes noticeable UI freezes during undo/redo or rubber-banding.
3. **Scaling Factor:** 50,000 pins represents a massive stress test (entire electric train/chassis). Achieving `< 20 ms` on 50k pins guarantees that standard automotive harnesses (~3,000 pins) recompute in **< 1–2 ms** (instantaneous).

---

## 3. Profiling Breakdown (Current Implementation)

Profiling of `NetBuilder.Build` on the 50,000-pin worst-case scenario:

| Phase | Time (approx.) | Share | Root Cause |
|---|---|---|---|
| **1. Indexing (`PinIndex`)** | **~70 – 75 ms** | 22% | `Dictionary<PinRef, int>` hashing of `Guid + Port + Pin` 50,000 times + `wiresByPin` dictionary allocations. |
| **2. Union + Grouping** | **~19 – 24 ms** | 6% | Union-Find on raw int arrays is fast (~3–5 ms), but grouping into `Dictionary<int, List<int>>` allocates 25,000 `List<int>` instances. |
| **3. Per-Net Processing** | **~180 – 205 ms** | **57%** | **Primary Bottleneck:** String allocations in `ComputeNetId`, `ValueDictionary` lookups into `document.Wires` for signals, list cloning `[.. groupMembers]`. |
| **4. Finalize & NetSet** | **~45 – 55 ms** | 15% | LINQ `OrderBy` across 25,000 strings, formatting fallback `"N{i+1}"` strings, and building two large lookup dictionaries (`_byPin` and `_byWire`). |

---

## 4. Root Causes & Technical Debt

### Bottleneck A: Massive String Allocations in `ComputeNetId`
```csharp
// Current code in NetBuilder.cs:
foreach (var c in sortedMembers[i].ToString()) // <-- Allocates 50,000 strings!
{
    hash = (hash ^ c) * Prime;
}
return new NetId(hash.ToString("x16", ...));   // <-- Allocates another 25,000 strings!
```
- `PinRef.ToString()` creates a formatted string `"{Device}:{Port}:{Pin}"` on every pin for every net.
- `hash.ToString("x16")` creates another heap string per net.

### Bottleneck B: High-Cost Lookups into AVL Tree `ValueDictionary`
- Inside `ResolveSignalName`, looking up wire properties via `document.Wires[id]` traverses a persistent AVL tree ($O(\log N)$) 50,000 times instead of flat $O(1)$ memory access, causing CPU L1/L2 cache misses.

### Bottleneck C: Pervasive Collection Allocations on the Heap
- `Dictionary<int, List<WireId>> wiresByPin`: 50,000 separate `List<WireId>` allocations.
- `Dictionary<int, List<int>> groups`: 25,000 separate `List<int>` allocations.
- Total Gen-0 GC allocation spikes to tens of megabytes during a single build.

---

## 5. Concrete Optimization Blueprint

### Phase 1: Zero-Allocation Hashing
- Replace `PinRef.ToString()` with direct hashing over memory:
  - Hash the 16 raw bytes of `DeviceId.Value` (`Guid`).
  - Hash character spans of `Port` and `Pin` (`ReadOnlySpan<char>`).
- Use `System.IO.Hashing.XxHash64` or inlined FNV-1a.
- Pre-size or convert `NetId` formatting using `string.Create(16, ...)` or hex byte formatting.

### Phase 2: Flatten Grouping (Prefix-Sum / CSR Format)
- Instead of allocating 25,000 `List<int>` instances for groups:
  1. Count group sizes into a flat `int[] groupCounts` indexed by root.
  2. Compute offsets (prefix sums) into a single flat `int[] groupMembersFlat`.
  3. Populate the single flat array in one pass.
- Eliminates 25,000 heap objects and improves cache locality.

### Phase 3: Flat Adjacency for `wiresByPin`
- Use a Forward Star / Linked-List array structure (`int[] head`, `int[] next`, `WireId[] wireIds`) to store pin-to-wire adjacency without creating `List<WireId>` objects.

### Phase 4: Pre-extracted Flat Wire Cache
- In the initial pass, cache `(WireId Id, string? SignalName)` in a dense flat array `WireRecord[]`.
- Net processing accesses the flat array in $O(1)$ without touching `document.Wires[id]` ($O(\log N)$).

### Phase 5: Pre-size Collections in `NetSet.Create`
- Initialize `_byPin` and `_byWire` dictionaries with exact capacities:
  ```csharp
  var byPin = new Dictionary<PinRef, Net>(totalPins);
  var byWire = new Dictionary<WireId, Net>(totalWires);
  ```
  Prevents multiple internal bucket resizes and rehashing.

---

## 6. Action Items & Timeline

1. **Short-Term (M3 Milestone):**
   - Align the perf test assertion in `tests/Dcad.Engine.Tests/NetBuilderTests.cs` with the maintainer decision in `docs/open-questions.md` item **D6** (`< 500 ms` for worst-case Release build) so the CI test suite passes without blocking other M3 deliverables.
2. **Medium-Term (Performance Pass before M5/Canvas):**
   - Implement Phase 1 (Zero-Allocation Hashing) and Phase 5 (Pre-sizing). This alone is expected to drop execution time by ~50–60% (from ~320 ms to ~120 ms).
3. **Long-Term (M6/M7 Scale Hardening):**
   - Implement Phase 2 (Flattened CSR grouping) and Phase 3/4 (Flat arrays) to bring 50k-pin execution under the strict **20 ms** threshold.

