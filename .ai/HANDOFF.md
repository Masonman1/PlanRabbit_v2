Success: Delete the 3-argument SaveProperties. Switch JobProperties.AcceptClick to the 5-argument form. Remove the listed CurrentFolder reads that do not change any external signature. Do not delete _holder or CurrentFolder.
Files: src/Workbench.Data/JobStore.SaveProperties.cs, src/Workbench.Editor/Job/JobProperties.xaml.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/Job/JobFolder.Ops.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- The 3-argument SaveProperties is gone. AcceptClick opens a ReadWrite connection on CurrentFolder and calls the 5-argument SaveProperties.
- SaveProperties disposes that connection before Release and Relocate so a rename can move the folder. _holder and CurrentFolder stay.
- OpenNewJob and ReopenLast pass null as the previous folder. OpenFolder skips the overlay clear when the passed folder equals the path, and reads the shown page from that folder. IsOpen, CanMove, Open, Delete, and Restore still read CurrentFolder.
