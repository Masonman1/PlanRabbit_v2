Success: Make raster progress updates non-blocking so the scheduler thread does not wait on the UI for every start or end event.
Files: src/Workbench.Editor/Job/IngestProgress.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- ReceiveRaster posts ApplyRaster with Dispatcher.BeginInvoke at DispatcherPriority.Send. The time string is still taken on the scheduler thread before the post.
- Send keeps each posted start or end ahead of the later Dispatcher.Invoke calls for phase text and Finish. ShowPhase and Finish are unchanged.
- A shut-down dispatcher aborts the post, and InvalidOperationException from the post is still ignored. ApplyRaster still matches the first open row with that title.
