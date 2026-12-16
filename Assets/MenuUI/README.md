# House Arrest main menu

Open `Assets/MenuUI/Scenes/MainMenu.unity`, select the Game tab and press Play.
The scene is separate from the starter scene. Build Settings are unchanged.

## Organization

- `Art/Backgrounds`: original night house background.
- `Art/Branding`: original bilingual game logo.
- `Art/Buttons`: normal/selected frames and selection accent.
- `Art/Icons`: the five menu icons.
- `Art/Footer`: wood bar, portraits and original footer reference artwork.
- `Fonts`: Noto Sans Bold and its SIL Open Font License.
- `Scripts`: menu presentation and selection handling.
- `Prefabs/MainMenu.prefab`: reusable canvas and menu hierarchy.
- `Scenes/MainMenu.unity`: ready-to-preview menu and Input System EventSystem.
- `Editor`: non-destructive scene generator and menu verification command.

## Design and interaction

The layout follows the supplied 1672 x 941 reference. The canvas uses an
1920 x 1080 reference resolution (16:9), with Noto Sans Bold button text at 24 px.
The layout scales uniformly and uses black letterboxing for other aspect ratios.
All source PNGs are copied unchanged; UV rectangles remove transparent button
padding without editing the artwork. The footer uses the supplied wood bar and
portraits with editable English text: Version v1.0 and © 2026.
Settings and Quit use the replacement icons supplied in the follow-up request.

The initial screen has no selection or accent. Clicking a button selects it. Up/Down or a
controller D-pad changes focus; Enter/Space or controller Submit activates it.
The selected frame and the single accent follow the focused/pressed row and
remain there when the pointer leaves. The accent is anchored at the selected
button's upper-right corner, within that row. All five labels use the same cream colour, including
Continue. Navigation wraps between the first and last rows.

## Gameplay integration

On the MainMenu controller, expand `Entries` and wire each `On Pressed` UnityEvent
to the appropriate gameplay, save, settings, credits or quit handler. These hooks
intentionally do not invent gameplay scenes or save data. Quit opens the exit confirmation. EXIT quits the built application (or stops Play
mode in the Editor); CANCEL closes the dialog; Esc inside the dialog confirms exit. Esc on the main menu opens
the dialog. The other buttons remain gameplay integration hooks.

The canvas prefab needs an EventSystem with InputSystemUIInputModule; the supplied
scene includes one. Avoid adding a second EventSystem to an existing game scene.

Use `Tools > House Arrest Menu > Verify Menu` to check all five selection states,
accent positions, selected artwork and Noto Sans text. The generator refuses to
overwrite an existing scene or prefab; edit the delivered assets directly.


## New Game loading screen

New Game opens the actual `Loading.unity` scene, fills all 11 blue segments
one at a time over at least three seconds while loading the destination, then
shows the full bar briefly before activating the next scene. `SampleScene` is
the current destination. Change `Next Scene` on the LoadingScreenController to
connect the team's gameplay scene when available. The target must already be
included in the game's build configuration; this change does not edit it.

The loading hierarchy is saved outside Play mode:

- `Assets/MenuUI/Scenes/Loading.unity`: open directly to inspect the full scene.
- `Assets/MenuUI/Prefabs/LoadingScreen.prefab`: editable background, logo, label,
  frame, empty slots, and eleven individually named blue segments.
- `MainMenu > LoadingScreen`: inactive prefab instance visible in the Hierarchy
  even when stopped; the actual Loading scene handles the runtime transition.

The loading canvas uses 1920 x 1080, the supplied night background and bar assets,
and the existing game logo and Noto Sans Bold font. No runtime hierarchy
construction is used for this loading screen.

The Unity Editor can open Loading directly without editing shared Build Settings.
When exporting a player, include MainMenu, Loading and the destination in that
build profile's scene list. The configured destination is passed into Loading.


## Button click sound

All five main menu buttons and the popup's EXIT/CANCEL buttons use the supplied
`Resources/MenuUIAudio/button_click.mp3`. Keyboard/controller activation uses the
same click handlers. Hover and focus changes do not play the sound. New Game and
confirmed exit wait for the short click to finish before changing scenes/quitting.
The temporary 2D player survives scene changes and cleans itself up after playback.


## Character selection

The New Game flow is now MainMenu -> Loading -> CharacterSelection -> Confirm -> Loading ->
the configured destination (currently SampleScene). Back or Esc from character
selection returns to MainMenu. The existing click audio is reused.

Open `Assets/MenuUI/Scenes/CharacterSelection.unity` to inspect the full saved
hierarchy outside Play mode. `Prefabs/CharacterSelection.prefab` contains the UI;
`Data/Characters` contains Alex, Leo, Mia and Nina CharacterData assets. The screen
uses the supplied ZIP artwork and the existing Noto Sans Bold font, scaled for
1920 x 1080. Card selection updates the highlight, name, head portrait, archetype,
trait icon/description, difficulty stars/tag and playstyle. Nina is named according
to the requested data, correcting the Mina typo in the fourth reference image.

CharacterData provides id, displayName, portrait, sprite, traitId, maxStrikes,
inventorySlots, safeBoxSlots, traitDescription and difficultyTag. Defaults are
3 strikes / 4 inventory slots / 2 safe-box slots. Leo has 4 strikes; Nina has
6 inventory slots and 3 safe-box slots. Trait effects are represented by data;
this menu does not modify other members' gameplay systems.

Confirm assigns `HouseArrest.MenuUI.GameSession.selectedCharacter` before loading.
This references the selected CharacterData and survives scene changes throughout
the run. It resets on a new Play session or when New Game is chosen from MainMenu.
Gameplay scripts can read `GameSession.selectedCharacter.id`, `.maxStrikes`,
`.inventorySlots`, `.safeBoxSlots`, `.sprite` and `.traitId` after confirmation.

Build profile scene lists need MainMenu, CharacterSelection, Loading and the
chosen destination when exporting. Shared project Build Settings are not edited;
the Editor preview supports opening the menu-owned scenes directly.


### Level selection

`Scenes/LevelSelection.unity` and `Prefabs/LevelSelection.prefab` contain the saved, editable level-selection hierarchy. Character confirmation opens Loading, then LevelSelection. Back opens Loading, then MainMenu; Change Character opens Loading, then CharacterSelection and retains the confirmed character.

Level 1 starts available with no earned stars. Levels 2 and 3 stay locked until the preceding level has been completed. `LevelProgress.CompleteLevel(levelNumber, stars)` records 1-3 stars under menu-owned PlayerPrefs keys and unlocks the following level. The screen displays the selected character from `GameSession.selectedCharacter`.

Start uses the existing dark/light blue button textures and click audio. Gameplay scene navigation is intentionally unconnected at the user's request. Shared Build Settings have not been changed; include LevelSelection in an export's scene list when preparing a build.
