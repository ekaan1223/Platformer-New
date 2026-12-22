# Memory Ball assets

## Runtime assets

- `Prefabs/MemoryBall.prefab` is the original blue memory ball.
- `Prefabs/DreamMemoryBall.prefab` is the purple-blue crystal variant with gold orbit rings and proximity cracks.
- `Runtime/MemoryBallVisual.cs` handles the floating, pulse, proximity glow, cracks, and dissolve effect.
- `Runtime/MemoryBallPickup.cs` runs the dissolve when the player interacts with the ball, then destroys the object.
- `Materials/` and `Meshes/` contain the visual assets used by both prefabs.
- The blue ball's `Outer Ring` scale is `0.9`. The dream ball's orbit radii are `0.65` and `0.74`, with line widths `0.045` and `0.035`.

## Memory system connection

Neither prefab contains a reference to the project's memory counter. `MemoryBallPickup` exposes an empty `On Collected` UnityEvent. The team's memory counter or UI can be connected to that event later in the Inspector. The pickup and dissolve work without that listener.

The prefabs use the project's existing `Interactable`, `InteractionData`, and `PlayerController` scripts. The Editor test setup also uses the project's Universal Render Pipeline package and a `PlayerController` prefab at `Assets/Prefabs Player/Player.prefab`. The interaction asset has no dialogue or sound, so pressing E only invokes the pickup event.

## Test setup

`Editor/MemoryBallTestSceneSetup.cs` is only for recreating the test scene. The scene is `Assets/Scenes/MemoryBallTest.unity`. Use `Tools > Memory Ball > Set Up Test Scene` in the Unity Editor.

For transfer to another project, copy the complete `Assets/Memories/MemoryBall` folder, including its `.meta` files. Make sure the destination project has the three existing project scripts listed above.
