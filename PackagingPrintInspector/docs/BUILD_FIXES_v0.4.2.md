# v0.4.2 Build fixes

- Fixed model discovery so the release script only accepts a real immediate Det/Rec bundle instead of recursively treating a parent source-code folder as a model root.
- The build now resolves Det and Rec directories separately and publishes only those two model folders.
- Shared model directory lookup explicitly supports the workspace-root `模型` folder and remains relocatable.
- The release script deletes stale `bin`/`obj` before restore/build.
- This also prevents portable ZIP/installers from accidentally including unrelated historical source trees through an overly broad model glob.
