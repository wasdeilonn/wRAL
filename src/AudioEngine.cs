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
public class AudioEngine : IDisposable
{
    private readonly IWavePlayer output;
    private readonly MixingSampleProvider masterMixer;
    private readonly MixingSampleProvider sfxMixer;
    private readonly MixingSampleProvider musicMixer;

    private readonly VolumeSampleProvider masterVolume;
    private readonly VolumeSampleProvider sfxVolume;
    private readonly VolumeSampleProvider musicVolume;

    private readonly List<SoundInstance> activeSounds = new();
    public Dictionary<string, SoundInstance> loopingById = new();

    private readonly WaveFormat engineFormat = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);

    public float MasterVolume { get => masterVolume.Volume; set => masterVolume.Volume = value; }
    public float SfxVolume { get => sfxVolume.Volume; set => sfxVolume.Volume = value; }
    public float MusicVolume { get => musicVolume.Volume; set => musicVolume.Volume = value; }

    public AudioEngine()
    {
        output = new WaveOutEvent();
        
        masterMixer = new MixingSampleProvider(engineFormat) { ReadFully = true };
        sfxMixer = new MixingSampleProvider(engineFormat) { ReadFully = true };
        musicMixer = new MixingSampleProvider(engineFormat) { ReadFully = true };

        sfxVolume = new VolumeSampleProvider(sfxMixer);
        musicVolume = new VolumeSampleProvider(musicMixer);
        
        masterMixer.AddMixerInput(sfxVolume);
        masterMixer.AddMixerInput(musicVolume);

        masterVolume = new VolumeSampleProvider(masterMixer);

        output.Init(masterVolume);
        output.Play();
    }

    public SoundInstance PlaySfx(CachedSound sound, float volume = 1f, float pan = 0f)
    {
        var instance = new SoundInstance(sound, sfxMixer, volume, pan, false);
        lock(activeSounds) activeSounds.Add(instance);
        return instance;
    }

    public SoundInstance PlayLoop(string id, CachedSound sound, float volume = 1f, bool isMusic = true)
    {
        StopLoop(id);
        var mixer = isMusic ? musicMixer : sfxMixer;
        var instance = new SoundInstance(sound, mixer, volume, 0f, true);
        
        loopingById[id] = instance;
        lock(activeSounds) activeSounds.Add(instance);
        return instance;
    }

    public void SetLoopPause(string id, bool paused)
    {
        if (loopingById.TryGetValue(id, out var instance))
        {
            if (paused) instance.Pause();
            else instance.Resume();
        }
    }

    public void StopLoop(string id)
    {
        if (loopingById.TryGetValue(id, out var instance))
        {
            instance.Stop();
            loopingById.Remove(id);
        }
    }
    
    public void FadeLooped(string id, float target, float time, EaseType ease = EaseType.Linear, Action onComplete = null)
    {
        if (loopingById.TryGetValue(id, out var instance)) instance.StartFade(target, time, ease, onComplete);
    }

    public void Update(float deltaTime)
    {
        lock (activeSounds)
        {
            for (int i = activeSounds.Count - 1; i >= 0; i--)
            {
                var s = activeSounds[i];
                s.Update(deltaTime);
                if (s.HasFinished || s.IsStopped)
                {
                    s.Stop();
                    activeSounds.RemoveAt(i);
                }
            }
        }
    }

    public void Dispose()
    {
        output?.Stop();
        output?.Dispose();
    }
}

public enum EaseType
{
    Linear,
    EaseIn,
    EaseOut,
    SmoothStep
}