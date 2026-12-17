# Gossip Stones Tracker HD v0.11
Fork of Drekorig (`Drekorig#2506`)'s [Gossip Stones Tracker](https://github.com/Draeko/ootr_gst/tree/ladder_version) for the [Ocarina of Time Randomizer](https://ootrandomizer.com)

Originally made by Hapax (`Hapax#1729`). **Work in progress.**

## [>>> Get the latest release <<<](https://github.com/tensai-qc/GSTHD/releases/latest)

**Install:** run `GSTHD-Setup-x.y.z.exe` (no admin rights needed), or unzip `GSTHD-x.y.z.zip` anywhere. Updating with the installer keeps your settings and layouts. No layouts are included: on first start, download one or import your own.

## What's new in this fork

Built on Hapax and Drekorig's tracker; your layouts keep working.

### Window & display
- Resize the tracker by dragging its edges, or pick an exact size (Settings → Size)
- Title bar and menus take your layout's colors
- The tracker reopens where you left it
- Settings, Layouts and Reload (Ctrl+R) are now under the **···** button in the title bar
- An orange dot on the **···** button tells you a new version of GSTHD is out

### Layouts
- **Download…** picks layouts from an online library, with a preview; a layout that needs a newer GSTHD is shown greyed out
- An orange dot tells you a layout you downloaded has a new version (never for a layout you changed)
- **Import Layout File…** adds a layout file from anywhere on your PC
- Download and Import warn when a layout uses fonts you don't have
- The Layouts menu lists the layouts of your GSTHD folder, with subfolders

### Tracking
- Mouse wheel on gossip stones and WotH boss icons
- An item dropped on a gossip stone can then be changed with the mouse wheel or a left click (Hookshot → Longshot...)
- WotH/Barren: Enter moves on to the next panel when one is full, double-click picks a suggestion, boss icons can now be cycled in reverse order too (fewer clicks to get to Twinrova)
- Sometimes hints: Enter goes to the next box, suggestions keep their spelling from the sometimes file
- Counters for any item, not just skulls (bombs, bow, beans...): custom steps (20, 30, 40), a color for the max, an optional hidden minimum, alignment options
- Go Mode: transparency fixed around icons, labels and backgrounds, adjustable glow

### Fixes
- Windows scaling (125 %, 150 %...) no longer alters the rendering
- A missing image no longer stops the tracker: you get a short list of what's missing
- A broken layout points to the problem (line, element)
- Dragging an item set with the mouse wheel no longer resets it

### For layout makers
- A background image, and a sometimes hints list per layout
- Default sections: set fonts, colors and sizes once for a whole category, for every layout in `settings.json`  or for one layout in its `AppSize` section
- Font sizes in px or decimal points (13.5pt)
- Rounded corners for text boxes and sometimes hints (`BorderRadius`)
- Images sorted into folders (Songs, Hints, Medallions...): layouts using the old names still work
- Groups (`Groups`): elements placed relative to their group, moved together
- Templates (`Template`): a group shared by several layouts, each changing only what differs
- Want your layout in the Download list? Send a pull request to [GSTHD-Layouts](https://github.com/tensai-qc/GSTHD-Layouts)
