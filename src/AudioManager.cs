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
public static class wralAudioManager
{
    public static AudioEngineBehaviour Behaviour;
    public static MusicData polytopiaMusicData;

    public static Dictionary<string, CachedSound> sounds = new();
    
    /// <summary>
    /// Play a one-shot sound by ID
    /// </summary>
    public static void PlaySound(string id, float volume = 1f, float pan = 0f)
    {
        if (sounds.TryGetValue(id, out var sound))
        {
            float masterMult = SettingsUtils.Volume; 
            float sfxMult = AudioManager.ShouldPlaySoundEffects() ? 1f : 0f;
            
            Behaviour.engine.PlaySfx(sound, volume, pan);
        }
        else
        {
            Main.logger.LogWarning($"Sound ID not found: {id}");
        }
    }

    private static bool TryGetSound(out CachedSound sound, string id, TribeType tribe = TribeType.None, SkinType skinType = SkinType.Default)
    {
        string style;
        if (skinType != SkinType.Default) style = "_" + EnumCache<SkinType>.GetName(skinType);
        else if (tribe != TribeType.None) style = "_" + EnumCache<TribeType>.GetName(tribe);
        else style = "";

        if (!sounds.TryGetValue(id + style, out var value))
        {
            sound = null;
            return false;
        } 

        sound = value;
        return true;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(AudioManager), nameof(AudioManager.PlaySFX))]
    private static bool SfxPatch(SFXTypes id, SkinType skinType = SkinType.Default, float volume = 1, float pitchMod = 1, float pan = 0)
    {
        if (TryGetSound(out var sound, EnumCache<SFXTypes>.GetName(id), TribeType.None, skinType))
        {
            Behaviour.engine.PlaySfx(sound, volume, pan);
            return false;
        }
        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AudioManager), nameof(AudioManager.FadeAudioSource))]
    private static void MusicPatch(AudioManager.AudioSourceTypes id, float to, float time = 0.6f, DG.Tweening.Ease easing = DG.Tweening.Ease.Linear, Il2CppSystem.Action onComplete = null)
    {
        if (id != AudioManager.AudioSourceTypes.TribeMusic) return;
        Behaviour.engine.FadeLooped("music", to * Behaviour.engine.MusicVolume, time, EaseType.Linear, () =>
        {
            if (GameManager.Instance.isLevelLoaded && to == 0f)
            {
                Behaviour.engine.SetLoopPause("music", true);
            }
        });
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(MusicData), nameof(MusicData.GetMusicAudioClip))]
    private static void GetMusic(TribeType type, ref AudioClip __result, SkinType skinType = SkinType.Default)
    {
        if (!TryGetSound(out var sound, "music", type, skinType))
        {
            Behaviour.engine.StopLoop("music");
        }
        else
        {
            if (Behaviour.engine.loopingById.TryGetValue("music", out var playingSound) && playingSound.name == sound.name && GameManager.Instance.isLevelLoaded)
            {
                Behaviour.engine.SetLoopPause("music", false);
            }
            else
            {
                Behaviour.engine.PlayLoop("music", sound, 0f, true);
            }
            __result = null;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AudioManager), nameof(AudioManager.VolumeChanged))]
    private static void OnGameVolumeChanged()
    {
        if (Behaviour?.engine == null) return;

        Behaviour.engine.MasterVolume = SettingsUtils.Volume;
        Behaviour.engine.SfxVolume = AudioManager.ShouldPlaySoundEffects() ? 1f : 0f;
        Behaviour.engine.MusicVolume = AudioManager.ShouldPlayTribeMusic() ? 1f : 0f;
    }
}