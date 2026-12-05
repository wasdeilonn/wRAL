using BepInEx.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Polytopia.Data;
using PolytopiaBackendBase.Common;
using UnityEngine;
using PolyMod;

namespace wRAL;
public static class Main
{
    public static ManualLogSource logger;
    public static void Load(ManualLogSource logger)
    {
        logger.LogMessage("wRAL Loaded");
        Main.logger = logger;

        Harmony.CreateAndPatchAll(typeof(wralAudioManager));

        ClassInjector.RegisterTypeInIl2Cpp<AudioEngineBehaviour>();

        var go = new GameObject("wralAudioEngine");
        UnityEngine.Object.DontDestroyOnLoad(go);
        wralAudioManager.Behaviour = go.AddComponent<AudioEngineBehaviour>();

        Loader.LoadMods(ref wralAudioManager.sounds);
    }
}