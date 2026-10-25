# Building systems from library objects

Open a project, select **Systems**, and click **System Libraries** beside **Add from DB**.

One shared, unsaved hierarchy appears on the left. Library tabs appear on the right above Available Objects; switching tabs changes the object list while preserving the tree, selected node, name, and description. Objects from different libraries can be added to the same hierarchy, for example a resistor and a wing directly under the SoI. AircraftLibrary is included. SimscapeLibrary, MathematicsLibrary, ApplicationLibrary, CAD_Library, SystemsEngineeringLibrary, and FEMAP_Library are excluded from this popup. BuildReferences contains dependency DLLs rather than an object library and does not have a tab.

1. Select the SoI root and enter its name and description.
2. Click **Add Configuration Item**, then name the new item.
3. **Add Existing System** opens a picker of the current project's systems. The chosen system and its project subsystems are attached beneath the selected tree item. Their database identities, properties, types, and WBS levels are retained; existing items' name and description fields are read-only in this draft. Removing an existing branch from an unsaved draft does not delete its database records. Save adds the new parent relationship while retaining its existing relationships. Duplicate tree entries and cycles are rejected.

4. Select a Configuration Item and click **Add Subsystem** to add a system container, or choose a class in **Available Objects** and click **Add Selected Object**. The search field filters the class list. Double-clicking a class also adds it.
5. The object popup lets you name the item and set its class properties. **Save to Hierarchy** adds the draft object below the selected tree item. Selecting the SoI creates a Configuration Item; selecting a Configuration Item or subsystem creates a subsystem.
6. Use **Edit Object Properties** to revise an object's properties. Edit a container's name and description directly above the tree. **Remove** asks for confirmation before deleting the selected draft branch.
7. Click the main **Save** button to create the entire shared hierarchy in the current project. The save includes objects from every library used in the tree. Closing discards the unsaved hierarchy.

The Systems list refreshes and selects the saved SoI. The new SoI has WBS level 1; Configuration Items have level 2; subsystem levels follow their depth. New nodes receive new system identities. Existing systems retain their identities and WBS levels. All saved nodes have parent/child database links and system JSON exports.

Library objects retain their original C# class. Classes that do not inherit from SE_System, such as Resistor, are associated with a system node through its **LibraryObjects** references. Their property values are saved in qualified `Library_<library>_<class>_<suffix>` tables, the `SystemLibraryObjects` registry, and individual JSON files. Qualified table names avoid collisions between classes from different libraries. Supported structural components are also saved through the existing SE_Component and typed structural tables and appear in their parent's Components group.

The class list contains public concrete data classes with a public parameterless constructor and inspectable properties. No external engineering application is started by browsing a tab. The packaged `SystemLibraries.json` catalog and application project references determine which library assemblies are available.

The **Save JSON files** checkbox is on by default. Turn it off to save system relationships, typed rows, and object properties in the database without exporting JSON files. Progress identifies the system being loaded or saved. Only existing systems with changed relationships or added objects are rewritten; untouched descendants retain their original properties and exports.

Save runs off the UI thread. Database rows, project membership, relationships, and JSON exports are saved together; an export failure rolls back the newly inserted rows and removes files written during the failed save. No existing system is replaced.
