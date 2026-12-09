---
title: Editor
nav_order: 10
---

# Editor

## Menus

| Menu | Entry |
|---|---|
| GameObject > UniSplines | Spline, Spline Node (in Prefab Mode they go into the open prefab) |
| Window > UniSplines | Tools, Bake Meshes |
| Tools > UniSplines | Update All Splines |
| Preferences > UniSplines | Defaults and colours |

## Scene tools

![Move tool](assets/editor-move-tool.png)

Select a `SplineContainer` and use the toolbar in its inspector. Every point and settings edit is one Undo step. These are not undoable: the bender's Bend and Enter edit mode, the object controller's Respawn, and the mover start-handle preview. See the [limits on the nodes page](modifiers-triggers-nodes.md#nodes) for node bindings.

| Tool | What it does |
|---|---|
| Select | Click, Shift or Ctrl/Cmd-click to toggle, drag to box select. Ctrl+A selects all, Delete removes points, F frames the selection. Dragging a point moves the whole selection on the camera plane. |
| Create | Click to add points. Placement is on the X, Y or Z plane (with an offset), on the camera plane, on a collider surface (with an offset), or inserted on the spline without changing its shape. Clicking the curve between two points inserts a point there. Shift-click appends instead. Clicking the first point closes the spline. A node can be created with each point. |
| Delete | A brush circle erases the points under it. |
| Move | World, transform or spline orientation, grid snap, and move on surface. |
| Rotate | Turns tangents and normals of one point, or of a group around its centre. Toggles choose tangents, normals or both. |
| Scale | Scales tangents and sizes. Toggles choose which. |
| Normal | Auto mode shows a disc around the spline direction. Free mode shows a rotation gizmo. Buttons: flip, look at camera, align with camera, calculate, six world axes, look at centre, perpendicular, rotate by degrees. |
| Mirror | Mirrors the spline across a plane with an axis, flip side, movable centre and weld distance. Apply or Revert. The preview follows point edits, undo and redo while the tool is open. |
| Shapes | Primitives with a live preview. See below. |
| Merge | Click an end marker of another spline to join. Options: end, weld, delete the merged spline. |
| Split | Click on the spline to split it. A closed spline opens at that point. A click at an end of an open spline does nothing. The new spline keeps the settings of the source. |
| Transform move, rotate, scale | Edits the transform while the points stay where they are in the world. |

Hotkeys while a spline tool is on: W Move, E Rotate, R Scale, T Normal and Y Mirror. The key of the active tool returns to Select. With the spline tool off, the keys go to Unity.

Create has a normal mode for new points: default, look at camera, align with camera, calculate, or one of the six world axes.

### Point operations

A dropdown in the inspector applies these to the selection, or to all points when nothing is selected, as one Undo step: centre to transform, move transform to the points, flatten along X, Y or Z (points, tangents or both), mirror along X, Y or Z, distribute evenly, and set Catmull-Rom tangents. The same operations are in `SplineOps` for scripts.

### Shapes

![Shapes](assets/editor-shapes.png)

Line, ellipse, rectangle, rounded rectangle, capsule, n-gon, star and spiral, each with its own parameters. Apply replaces all points in one Undo step. Presets save the current spline as an asset in a folder (default `Assets/SplinePresets`) with the Save Current Spline button. Use applies one, and Delete removes it.

### Inspector panels

![Modifier handles](assets/editor-modifiers.png)

The container inspector has the settings, a Closed toggle (unchecking it breaks the spline at the selected point when exactly one point is selected, and at the first point otherwise), an Info panel, a Drawing panel and the marker groups. Trigger handles show while a group is expanded and can be dragged in tools that do not pick points.

Every `SplineConsumer` inspector draws its spline and the clip range, warns when the spline is missing, and has clip sliders (two on a closed spline). Modifier entries have range handles in the Scene view: drag the ends and the inner ends, and hold Shift to slide the whole region. Draw All on a modifier draws the regions of all its entries. On mesh generators the Mesh Scale modifier is the fifth group in the same foldout. Modifiers are edited one object at a time.

The `SplineNode` inspector connects a spline point to the node, picks a point in the Scene view, selects and swaps tangents, and removes a connection.

## Preferences

Preferences > UniSplines sets the defaults for new splines and the editor colours. Defaults: type `CatmullRom`, space `Local`, sample rate 10, 2D off, always draw off, point size 1, handle size 0.08, line thickness 2, start in create mode off, and the preset folder `Assets/SplinePresets`. Colours: spline, point, handle, selection, tangent and normal. Reset To Defaults restores everything.

## Tools window

![Tools window](assets/editor-tools-window.png)

Window > UniSplines > Tools has seven tabs. Tabs that need a spline show a hint when none is selected.

| Tab | What it does |
|---|---|
| Terrain | Levels a terrain along the selected splines. |
| Import | Imports SVG and CSV files. |
| Export | Exports SVG and CSV files. |
| Catenary | Turns a spline into a hanging cable. |
| Spawn | Places prefab instances along a spline in the editor. |
| Update | Rebuilds every spline and consumer in the open scenes. |
| Explorer | Lists every spline in the scene. |

### Terrain

Select splines and click Level. The scene's terrain is found automatically. Settings: brush radius (default 2, multiplied by the point size at each position), feather (default 3) and height offset (default 0). Inside the radius the terrain takes the spline's height, then blends back over the feather distance. The heightmap, path mask and feather profile are previewed. Apply keeps the new heights and Revert restores the original ones.

### Import

SVG import takes a file, a scale factor (about 0.01 suits pixel drawings) and a facing axis. It creates one parent named after the file, with one Bézier spline per subpath. It reads `path` (commands M, L, H, V, C, S, Q, T, A and Z), `line`, `polyline`, `polygon`, `rect`, `circle`, `ellipse` and the `transform` attribute. Not supported: `use` and `symbol`, `defs`, clip paths, masks, patterns, markers, nested `svg` viewports, CSS transforms, units other than plain numbers, text, and stroke or fill styling.

CSV import reads a header row and splits splines by a `Spline` column or by blank lines. A file with no header is read as x, y, z columns. The separator (comma, semicolon or tab) is detected, and a `;` file may use decimal commas. Columns: `PositionX/Y/Z`, `TangentInX/Y/Z`, `TangentOutX/Y/Z`, `NormalX/Y/Z`, `Size`, `ColorR/G/B/A` and `Spline`. With any tangent column the splines are Bézier with broken tangents, otherwise Catmull-Rom. There is no column for spline type or for closed.

### Export

SVG export projects the selected splines on the projection axis. CSV export writes the columns you pick, in the order you choose.

### Catenary

Select a spline and click Preview to draw the hanging cable. Settings: mode (`Sag` or `Slack`, default `Sag`), the amount (default 1), points per span (default 4) and the gravity direction (default down). Apply changes the points as one Undo step. Revert removes the preview. The same maths is in `SplineOps.CatenaryBySag` and `CatenaryBySlack`.

### Spawn

Add prefabs, then choose a distribution (a count, default 10, or a spacing, default 2), an order (ordered or random with a seed), an alignment (align to spline or upright), and random position, rotation and scale ranges. Spawn creates the instances, linked to their prefabs. Respawn replaces them, and Delete Batch removes them.

### Explorer

Lists every spline with its type, point count, length and number of consumers. Clicking a name selects and frames the spline. The search box filters by name, and Always Draw All and Always Draw None switch drawing for every spline.

## Baking

Every mesh generator inspector has a Bake button. Window > UniSplines > Bake Meshes bakes many generators at once.

| Option | Meaning |
|---|---|
| Save Format | `MeshAsset`, `Obj` or `Scene` (a scene object). |
| Generate Lightmap UVs | A mesh asset gets a second UV set. An OBJ gets it through the importer. |
| Make Static | Marks the baked object static. |
| Permanent | Removes the generator component. Without it, the generator is only disabled. |
| Remove Spline | Also removes the spline when nothing else uses it. |

One Ctrl+Z restores everything. An extrude source mesh with Read/Write off shows a warning.
