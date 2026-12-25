# Reused movement code

Source: `C:/Users/UNIyu/Documents/大学/ゲームプログラミング及び演習/UnityProjects/AmongUsRecreation/Assets/SkeldPrototype/Scripts/Player/`

`CrewmateMotor.cs` and `CameraFollow2D.cs` are copied from the user's existing project. Only the namespace changes from `SkeldPrototype` to `ChitoseDepot.Reused`; method bodies are unchanged. The original project is read-only throughout this work.

`DepotPlayer.cs` adapts the existing WASD input pattern, replacing CrewLife/task/meeting dependencies with the new scene-transition lock. `DepotComputer.cs` uses the existing TaskStation proximity-and-E interaction pattern, with an additional line-of-sight check. No Among Us images, NPC logic, roles, tasks, killing, vent or meeting systems are imported.
