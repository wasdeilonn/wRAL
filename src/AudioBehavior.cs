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
using System.Globalization;
using Cpp2IL.Core.Extensions;
using Il2CppSystem.Linq;
using MonoMod.Utils;
using Newtonsoft.Json.Linq;
using PolyMod.Json;
using PolyMod.Managers;
using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using PolyMod;


namespace wRAL;

public class AudioEngineBehaviour : MonoBehaviour
{
    public AudioEngine engine;

    private void Awake()
    {
        engine = new AudioEngine();
        // Sync initial volumes
        engine.MasterVolume = SettingsUtils.Volume;
        engine.SfxVolume = AudioManager.ShouldPlaySoundEffects() ? 1f : 0f;
        engine.MusicVolume = AudioManager.ShouldPlayTribeMusic() ? 1f : 0f;
    }

    private void Update()
    {
        engine.Update(Time.deltaTime);
    }

    private void OnDestroy()
    {
        engine.Dispose();
    }
}