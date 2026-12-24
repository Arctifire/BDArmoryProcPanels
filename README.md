# BDArmory Procedural Armour Panels

An add-on for BDArmory (Continued) that adds two free-form armour panels and a mesh armour part. They appear in the
editor under BDArmory's Armor category and under Structural.

## BD Freeform Armor Panel
This is the standard BDArmory panel with its size limits taken off and wing controls added:

* **Span, Root width, Tip width, Tip offset (sweep)** work like procedural wings. Each one goes
  from 0.01 m to 32 m, where the stock panel's sliders go from 0.1 m to 16 m. A tip width or
  root width of 0 makes a triangle.
* **Flip shape** mirrors the panel. Use it when one panel of a mirror-symmetry pair comes out
  backwards. It only affects the panel you click.
* **Vertex mode** lets you move any of the four corners, or any of the four edges, on its own.

## BD N-gon Armor Panel
* **Sides** (3–48), **Width**, **Length** and **Rotation**. Use 32 or more sides for a disc.
* **Vertex mode** lets you move any vertex or any edge on its own.

## Sliders
The size and offset sliders are stepped on a log scale. Each notch to the right is a bigger value,
and the step grows with the value. Within each decade the steps go 1.0–1.9 by 0.1, then 2.0–4.8
by 0.2, then 5.0–9.5 by 0.5. So a 0.01–32 m slider reads 0.01, 0.011 … 0.1, 0.11 … 1, 1.1 … 10, 11 … 32,
and the signed sliders (tip offset, vertex offsets) mirror that around 0. Turn on KSP's # (numeric)
slider mode to type an exact value instead.

## Vertex mode
Vertices are edited in their own build mode, next to Place, Move, Rotate and Root. Its button sits after the last tool in
the row, so it comes after Stapler's when Stapler is installed. The key is the number of its place in the row: **5**, or
**6** with Stapler. Press it again to go back to the tool you were using. You can set another key in `Settings.cfg`.

* **Click** a freeform, N-gon or mesh panel to show its handles. **Shift-click** another one to edit both.
* **1**, **2** and **3** choose what clicks select, like in Blender: vertices, edges or faces. Only that kind can be clicked.
  Switching keeps whatever is completely selected. KSP's own 1, 2 and 3 keys (Place, Move and Rotate) work again once you leave this mode.
* BDArmory's own panels can't be edited. **Weld mode** turns them into mesh panels, which can.
* Clicks never pick up, copy or place parts in this mode. Leave the mode to go back to building, which hides the handles.
* **Edit shape** and **Edit mesh** in a panel's right-click menu do the same as clicking it, and switch to this mode.
* **Angle snap** (the editor's own button, or **C**) turns vertex snapping on and off. With it on, a vertex you drag or add
  snaps to nearby vertices, and **Ctrl** snaps to a 5 cm grid. With it off, nothing snaps.
* The arrows are the ones from the editor's Move tool, and so is the **Absolute / Local** button. **Local** arrows follow the
  panel's own axes, and **Absolute** ones follow the editor's. **F** switches between them, except while the
  selected mesh vertices can make a new edge (two of them) or face (three or more), when F makes that.
* **T** shows every freeform, N-gon and mesh panel on the craft as a wireframe, until you press it again or leave this mode.
  You can then click any vertex or edge on any of them, whatever is in front of it. Faces can't be clicked. While they're solid, vertices and edges behind
  any of these panels are hidden and can't be clicked. You can change the key in `Settings.cfg`.

## Weld mode
Joins armour panels into one mesh panel. Its button is next to Vertex, and its key is the one after Vertex's: **6**, or **7**
with Stapler. It takes mesh, freeform and N-gon panels and BDArmory's own (adjustable, triangle and old fixed-size ones),
in any mix.
1. **Click** every panel you want. They light up orange, and stay orange while they're selected. Click one again to take it out. **Select all on craft** takes every one.
2. Press **Weld** in the window.

* **Clicks include symmetry counterparts** is on at first, so both sides of a symmetry pair are selected. Turn it off to
  weld one side only.
* **Mirrored panels: one mesh per side** is on at first. Panels that are mirror images of each other go into two meshes, one
  per side, which are each other's symmetry counterpart: moving or editing one does the same to the other. Panels without a
  mirror image, such as ones on the centreline, go into a third mesh. With it off, everything goes into one mesh.
* The two sides can't be linked with symmetry when the root part is itself in one of them, or the panels mirror across a
  different direction than the root part's. They're still two meshes then, and a message says so.
* Every welded mesh is attached to the craft's root part. If the root part is one of the panels, the mesh it's in is the new root.
* Nothing moves: every corner stays where it was, and other parts stay attached. What was on a panel's attachment node is
  surface attached to the mesh instead, because mesh armour has no nodes.
* Corners within 1 mm of each other become one vertex.
* One mesh has one armour thickness and material, so panels that differ are welded separately. The mesh
  takes the paint of the panel closest to the craft's root part.
* **Merge angles** and **Hitbox** come from the mesh panel closest to the root, if there is one. A **Flat** hitbox becomes
  **Exact**, because it can't follow several panels.
* Panels on the other side that weren't welded stay, without symmetry.
* A mesh can reach 32 m from its middle. If it would be bigger, nothing is changed. There's no limit on vertices.
* **Turn into mesh panels, not joined** makes each selected panel a mesh panel of its own. These keep their symmetry, so
  counterparts always come along.
* **Ctrl+Z** brings the panels back.

## Editing the flat panels
Click the panel in Vertex mode:
* Every corner has a handle (yellow) while selecting vertices (**1**), and every edge has one at its midpoint (cyan)
  while selecting edges (**2**). While selecting faces (**3**), clicking the panel selects all of it. **Hovering** only brightens a handle.
* **Press and drag** a handle to select it and move it in one motion. An edge handle selects both of
  its corners. Pressing a handle that's already selected drags the whole selection.
* **Shift-press** adds a handle to the selection or removes it. Anything selected turns red.
  **Clicking away** clears the selection.
* **Arrows:** drag an arrow to move the selection along that axis, or the centre to move it freely across the panel.
  Corners can't leave the panel, so an arrow that points straight out of it isn't shown (the green Y one, in Local). On a
  tilted panel in Absolute, a corner goes as far along the axis as you drag, staying on the panel. Only one set of arrows exists at a time, across all
  armour parts.
* While dragging, **Alt** gives 1/10 speed. With angle snap on, dragged corners snap to the vertices of other armour
  panels and mesh armour on the craft, using the closest point on this panel's plane, and a green marker shows the
  snap. **Ctrl** snaps to a 5 cm grid and **Shift** turns snapping off while you hold it. Right-click or Esc cancels a drag.
* If a move would make two edges cross, the drag stops at the last valid position.
* The PAW still has **Select**, **Move** (vertex/edge), **Offset X / Z** (vertex mode) or
  **Push out / Slide** (edge mode) for exact values. **Reset selected** and **Reset whole shape**
  undo your moves.

The main sliders keep working after you've moved vertices, because the moves are stored as offsets on
top of them. Concave shapes such as stars, notches and L-shapes work, and their hitboxes follow the cut-outs.
A slider edit that would make two edges cross is undone, and a message explains why.

## BD Mesh Armor
Armour you model yourself, like edit mode in Blender, all in one part. Click it in Vertex mode:

* **Vertices** have yellow handles while selecting vertices (**1**), and **every edge** has a cyan handle at its midpoint
  while selecting edges (**2**). Anything selected keeps its handles.
* **Hovering** a handle only makes it brighter. It never selects anything or moves the arrows.
* **Press and drag:** pressing on a vertex or edge handle selects it and starts dragging it straight
  away, in one motion. Pressing on a handle that's already part of the selection drags the whole
  selection. A press without moving just selects.
* **Click a face** while selecting faces (**3**) to select it. **Shift-click** adds a face to the selection or removes it.
* **Shift-press** adds a handle to the selection or removes it. Anything selected turns red.
* **Clicking away**, anywhere that isn't a face, a handle, an arrow or the UI, clears the selection and hides the arrows.
* The **three axis arrows** (red X, green Y, blue Z) and the centre handle sit on the selection.
  Only one set exists at a time, on the mesh part you last pressed. Faces, extrude, merge, delete and
  the X/Y/Z fields work on the selection.
* **Dragging an arrow** moves the selection along that axis.
  * Movement is continuous, with no steps, down to fractions of a millimetre.
  * Hold **Alt** for 1/10 speed.
  * With angle snap on, near another vertex it slides to the point on the axis closest to it (green marker). **Ctrl**
    snaps to a 5 cm grid. Hold **Shift** to stop all snapping. With angle snap off, nothing snaps.
  * Press right-click or Esc to cancel a drag.
* **Centre handle** where the arrows meet: drag it to move the selection freely across the
  screen plane. Alt, Ctrl and Shift work as they do on the arrows. With angle snap on, near another vertex, the closest
  selected vertex snaps exactly onto it.
* **Selection X / Y / Z** fields show where the selection is. Slide them, or turn on KSP's # numeric
  mode and type exact coordinates. The selection moves by the difference.
* **Keys** work with the cursor over the 3D view:
  * **N** adds a vertex under the cursor. With angle snap on it snaps to a nearby vertex, otherwise it lands on the surface
    under the cursor, otherwise on a plane through the selection that faces the camera.
  * **F** with two vertices selected makes an edge between them. Edges have no armour of their own: extrude them (**E**)
    or build faces on them.
  * **F** with three or more makes a face from them, in click order. If that order would cross itself,
    the vertices are sorted around their centre.
  * **E** extrudes: it copies the selection and joins selected edges to the copies with new faces.
    Then drag an arrow to pull it out.
  * **M** merges the selected vertices.
  * **Delete** removes what's selected:
    * While selecting vertices (**1**), the vertices and everything on them.
    * While selecting edges (**2**), the edges and the faces on them. The vertices and other edges stay.
    * While selecting faces (**3**), only the faces. Their vertices and edges stay.
* **Merge vertices in the same place** in the menu goes over the whole mesh and makes one vertex of every group that shares
  a position (within 0.1 mm). It doesn't matter what's selected.
* **Merge angles** in the menu is on by default. With it off, faces that meet at an angle don't share mitred corners: each
  is a plate of its own with square edges, like a separate flat panel. Faces that carry straight on are still one plate.
* With **Merge angles** on, the faces become one continuous plate of the BDArmory armour thickness, like Blender's Solidify
  with even thickness. Every vertex is pushed out along the average of the faces around it, so folds
  and joins between faces have no gaps. The plate stays the full thickness where faces meet at an
  angle, and side walls only go on open edges. Faces that only share a corner each keep their own thickness there, and
  a fold sharper than 60° gets a flat edge instead of a long point. Vertices in the same place count as one. Faces can sit at any angle and don't have to be flat,
  and with **Hitbox** on Exact every triangle gets its own hitbox. BDArmory sees one panel whose area is the sum of the faces, so the whole mesh shares one
  thickness and one material.
* **Ctrl+Z** undoes the last mesh edit if that was the last thing you did: a finished drag, a new
  vertex, a face, extrude, merge, delete or a typed coordinate. Press it again to step back through
  earlier mesh edits. If the last thing was a normal KSP action, such as attaching, moving or deleting
  a part, or once there are no mesh edits left, Ctrl+Z is KSP's normal undo.
* **Symmetry:** edits copy to symmetry counterparts. With radial symmetry the counterparts get the
  same shape. With mirror symmetry each vertex is reflected across the mirror plane, so the other side
  is a true mirror image. You can edit either side.
* There's no limit on vertices, but big meshes are slower to edit and make bigger craft files. Above 1,500 vertices (or
  lines), only the handles around the cursor and the selected ones show. Use the **Simple** hitbox for detailed meshes.
  To set a limit, add `maxVerts = <number>` to the `ModuleBDMeshArmor` module in `MeshArmor.cfg`.
* Vertices stay within ±32 m of the part's origin (`maxSize` in the same file).
* If another mod (EditorExtensions, say) also uses N, F, E or M, both act on the key.

## Mesh armour hitboxes
**Hitbox** in a mesh panel's right-click menu sets what shots hit. The panel looks the same with all of them.
* **Exact**: one hitbox per flat patch, so nearly one per triangle on curved shapes. Tens of thousands of them on one
  craft can hang the game at launch.
* **Simple**: at most the number you pick (1 to 128), wrapped around chunks of the mesh.
* **Flat**: one flat plate through the middle of the mesh, as thick as the armour. The panel is physicsless: it has no
  rigidbody or joint, its mass is carried by the part it's on, and it doesn't float. A craft's root part always gets
  physics. BDArmory ignores the target's own speed when a bullet hits a physicsless part.

## Draggers
Handles and wireframes are drawn on top of other parts, so the craft never covers them. The ones behind this mod's
armour panels only show in wireframe (**T**). The arrows are drawn the way the editor's Move tool draws them. **Ctrl+H**, or **Hide all draggers** in a freeform or N-gon panel's menu, hides every one of them on the craft at once,
and pressing it again brings them back. The sliders keep working while
they're hidden. You can change the hotkey in `Settings.cfg`.

## Paints (TURD / TexturesUnlimited)
If TexturesUnlimited and TURD are installed, all three parts get the same paints TURD gives BDArmory's
own procedural panels:
* Light Gray Steel and Carrier Deck.
* TURD's "Bob Ross" recolour paints: Plain, Camo, Digital Camo, Dazzle, Deck and Stained Glass, with
  the recolour GUI for your own colours.

The patch is in `Patches/TURD_BobRoss.cfg` and reuses TURD's texture sets. Without TURD the parts keep
the plain BDArmory variants.

## How it fits with BDArmory
Armour thickness, armour material and hull material use BDArmory's own sliders. The panel's
thickness follows the armour thickness, and the mod passes BDArmory the panel's real surface area.
Mass, cost and the maximum armour thickness therefore follow the shape. Both panels support symmetry.
On the freeform panel, the root and tip nodes stay centred on the root and tip edges, and a part
attached to the tip moves along with it.

## Requirements
* KSP 1.12.x
* A recent BDArmory (Continued). Any version that includes BD_PanelArmor will do, since this mod
  uses its armour system and panel textures.
* ModuleManager (BDArmory already needs it)

## Build
Either `dotnet build` in `Source`, or `build.sh` (needs `mcs`):
```
MANAGED=<KSP>/KSP_x64_Data/Managed BDA=<KSP>/GameData/BDArmory/Plugins/BDArmory.dll ./build.sh
```
Both put `BDArmoryProcPanels.dll` in `GameData/BDArmoryProcPanels/Plugins/`. Close KSP before replacing it.

## Install
Copy `GameData/BDArmoryProcPanels` into your KSP `GameData` folder, next to `BDArmory`.

## Notes
* Both part names contain "armor", because BDArmory only treats a part as an armour panel when its
  name does. If you rename the parts, keep "armor" in the name.
* You can change `maxSize`, `minSize`, `maxSides`, `dragSnap` (m), `handlePickPixels` and `vertexSnapPixels` in the part .cfg files. Keep `maxSides` at 60
  or below so convex shapes stay under Unity's 255-triangle limit for a single collider.
