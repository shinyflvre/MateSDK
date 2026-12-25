# **MateSDK**

NOTE: THERE IS CURRENTLY NO WIKI FOR THIS SDK!

MateSDK is a Software Development Kit (SDK) for creating modifications for MateEngine 2.
It allows you to create custom content and mods that can be safely published to the Steam Workshop.

## **Installation**
Create a folder inside your current Unity Project (Supported Unity 2022 up to Unity 6.X, Unity 7.X) and call it "MateSDK"
Drop the content from this Repository inside this folder. The Unity Toolbar will now show a new tab "MateEngine". Click it and choose MateSDK.

Currently theres no .unitypackage so please just use this way to install the MateSDK.

## **Supported Features**

MateSDK currently supports:

- Creation of custom Sound Packs and Voice Packs.
- Creation of VRM 0.0 and VRM 1.0 avatars.
- Creation of `.ME` and `.ME(2.X)` avatars.
- Creation of MMD avatars (`.PMX`).
- Creation of MMD Dance Motion animations (`.VMD`).
- Creation of custom dance animations (`.anim` and `.vmd`).
- Creation of custom content for **MateEngine: Stage Life! [DLC]**.
- Creation of AssetBundle mods using supported Unity components.
- Conversion of VRChat avatars into fully functional `.ME(2.X)` avatars, including automatic conversion of PhysBones and PhysBone Colliders to MEPhysics.

## **AssetBundle Mods (.ME)**

For security reasons, AssetBundle mods are subject to the following restrictions:

- HTTP requests and unauthorized network communication are prohibited.
- Custom C# scripts, assembly loading, and other forms of code injection are prohibited.
- Mods that violate these restrictions will be rejected by the MateEngine runtime.

## **Advanced Modding**

If you want to create more advanced modifications that require custom scripts, you may contact me to request access to the MateEngine 2 source code.

Alternatively, you can wait for the public release of **ME Visual Graph**, a visual scripting system currently in development that will allow creators to build more advanced and interactive modifications without requiring custom C# scripts.

## **LICENSE**
MateProV2 License. 
https://github.com/shinyflvre/Mate-Engine/wiki/MateEngine-Pro-License-(v2.1)

The License may be changed at any time i want to change it.
