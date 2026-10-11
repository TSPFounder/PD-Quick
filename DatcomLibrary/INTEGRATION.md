# DatcomLibrary in PD Quick

Source snapshot from the local DatcomLibrary and its AircraftLibrary dependency. The original local repositories and their working changes are preserved. Projects use PD Quick project references instead of Debug-output DLL references. Excel interop uses a pinned package rather than a machine-specific COM build step. Excel automation still requires desktop Excel at runtime.

Both projects are included in PD Quick.sln, and the WPF application references DatcomLibrary. This integration adds the classes and existing DATCOM input/output APIs; it does not install a DATCOM solver or add a new UI workflow.

Compatibility updates in this bundled copy use CAD_Thread, qualify Structure.Bearing, and rely on SE_System to initialize Plants/SensorGroups. DATCOM_Model initializes SpeedRegimes. The original source repositories were not modified. The solution and application build on .NET 10; the pinned Excel interop package replaces registry-dependent COM build references.
