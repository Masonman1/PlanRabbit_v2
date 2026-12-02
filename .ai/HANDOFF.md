Success: Geometry schema is created only on the first geometry write
Files: src/Workbench.Data/GeometryStore.Open.cs, src/Workbench.Data/GeometryStore.WriteInstance.Create.cs, src/Workbench.Data/GeometryStore.WriteSection.cs, src/Workbench.Data/GeometryStore.WriteInstance.Bag.cs, src/Workbench.Data/GeometryStore.LoadJob.cs, src/Workbench.Data/GeometryStore.LoadPage.cs, src/Workbench.Data/GeometryStore.ReadSection.cs, src/Workbench.Data/GeometryStore.DeleteSection.cs, src/Workbench.Data/GeometryStore.Visibility.cs, src/Workbench.Data/PageStore.Delete.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- GeometryStore.Open does not call RequireSchema. WriteInstance, WriteSection, and WriteInstanceBag call RequireSchema before their transaction.
- LoadJob, LoadPage, ReadInstanceProperties, ReadInstanceProperty, DeleteSection, DeletePageSections, DeleteInstance, and the visibility writes skip when the geometry table they read is missing.
- RemoveGeometry returns when GeometryInstance, GeometryBag, GeometrySection, GeometryPoint, and GeometryEdgeFlag are all absent. WriteInstance still creates GeometryInstancePage.
