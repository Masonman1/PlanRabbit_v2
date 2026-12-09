Success: Add a pure-write disk-speed measurement that reports sustained MB/s, while leaving every existing ingest timer in place.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.TiffEncode.cs
Deviation: none
Notes for next session:
- pure-write is the finished-buffer TIFF write in SavePaletteTiff. quantize, pack-rows, and tiff-io still print.
- The line is ingest-timing pure-write <ms> ms bytes=<file length> MB/s=<rate> page=<index>. MB/s is file length / 1024 / 1024 / elapsed seconds.
- Child stdout still relays any ingest-timing line, including pure-write.
