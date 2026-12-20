# Unity CI probe

Minimal Unity 6 project used to prove that an Android APK can be built in the cloud
(GitHub Actions) from an account that has never had the Unity Editor installed on a
machine with a screen.

The build is driven entirely by `Assets/Editor/BuildScript.cs`: it creates a scene
(camera + light + rotating cube), saves it, and runs `BuildPipeline.BuildPlayer` for
Android. No Unity Editor is needed locally.
