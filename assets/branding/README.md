# ELVIN — Phase 7A branding / Royal Amethyst
Version: 7A-preview-v1

## Files
- elvin.ico: multi-resolution Windows icon, transparent, 16, 20, 24, 32, 40, 48, 64, 96, 128 and 256 px.
- elvin-master.png: 1254x1254 transparent master artwork.
- png/: transparent raster exports for future UI and installer use (16–512 px).
- size-preview.png: visual reference on dark and light backgrounds, left to right 16, 24, 32, 48, 64, 128 px.

Use the same brand independently of the selected in-app character appearance.
Use elvin.ico for the Win32 executable icon and WPF window/tray icon resources.
Use PNG versions for the installer or other branded UI as appropriate.
Ensure native icon ownership/disposal on replacing the tray icon. Check the tray at real Windows scaling and on both themes.
These files are branding only and must not overwrite character sprite packages or animation manifests.
