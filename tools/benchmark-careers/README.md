# Headless career benchmark

Run from the repository root with the .NET SDK in `global.json`.

```sh
# Seeds 1–18, up to 18 concurrent workers, through the 32-year mark.
dotnet run --configuration Release --project tools/benchmark-careers

# Optional one-year run with 18 careers, six workers and snapshots.
dotnet run --configuration Release --project tools/benchmark-careers -- 1 18 6 /tmp/career-bench
```

The optional positional arguments are years, careers, workers and a snapshot directory. Use an empty directory for each snapshot run. Existing files are never overwritten.

The benchmark uses the game’s simulation and data with the test suite’s career bot. Odd seeds raid and even seeds trade. Two untimed 150-day careers warm the runtime and shared chart. The clock stops after every bot completes the turn that reaches or passes the calendar target. This includes active sailing, trade and combat. The bots skip voluntary story and treasure chains.

Batch metrics include elapsed seconds, throughput, average CPU cores, end-of-batch resident memory, managed allocations, generation-zero collections, world ticks and captures. The timer excludes the build, data load, warm-up, serialization and output. For comparable measurements use the same arguments, machine, SDK and garbage collection mode. The first two lines report data load, warm-up and garbage collection mode.

The per-seed SHA-256 hashes cover the full serialized endpoint and can be compared between revisions or worker counts. If a career is in a fight or another unsavable state, the hash covers the two serialized records for career state and world state. The corresponding `.jsonl` snapshot is for comparison and cannot be opened as a career save.
