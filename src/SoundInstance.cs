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
public class SoundInstance
{
    public string name;
    private readonly CachedSoundSampleProvider _source;
    private readonly ISampleProvider _loopingWrapper;
    private readonly ThreadSafeVolumeProvider _volumeProvider; // replaces VolumeSampleProvider
    private readonly MixingSampleProvider _mixer;
    private readonly StereoPanProvider _panProvider;
    private readonly bool _loop;
    
    public bool IsStopped { get; private set; }
    public bool IsPaused { get; private set; }

    // Fade state — only written from Update() on main thread
    private bool _fadeActive;
    private float _fadeDuration;
    private float _fadeElapsed;
    private float _fadeStartVolume;
    private float _fadeTargetVolume;
    private EaseType _fadeEaseType;
    private Action _onFadeComplete;

    public bool HasFinished => !_loop && _source.HasEnded;

    private float _logicalVolume; // What the main thread thinks volume is

    public float Volume
    {
        get => _logicalVolume;
        set
        {
            _logicalVolume = Math.Clamp(value, 0f, 1f);
            _fadeActive = false;
            _onFadeComplete = null;
            // Smooth over ~5ms to avoid click even on instant sets
            _volumeProvider.SetVolumeSmooth(_logicalVolume, 0.005f);
        }
    }

    public float Pan
    {
        get => _panProvider.Pan;
        set => _panProvider.Pan = Math.Clamp(value, -1f, 1f);
    }

    public SoundInstance(CachedSound sound, MixingSampleProvider mixer, float startVolume, float pan = 0f, bool loop = false)
    {
        name = sound.name;
        _mixer = mixer;
        _loop = loop;
        _logicalVolume = startVolume;

        _source = new CachedSoundSampleProvider(sound);

        _loopingWrapper = loop
            ? new LoopingSampleProvider(_source)
            : (ISampleProvider)_source;

        // ThreadSafeVolumeProvider applies volume per-sample on the audio thread
        _volumeProvider = new ThreadSafeVolumeProvider(_loopingWrapper, startVolume);

        _panProvider = new StereoPanProvider(_volumeProvider)
        {
            Pan = Math.Clamp(pan, -1f, 1f)
        };

        _mixer.AddMixerInput(_panProvider);
    }

    public void Pause()
    {
        IsPaused = true;
        _volumeProvider.SetPaused(true);
    }

    public void Resume()
    {
        IsPaused = false;
        _volumeProvider.SetPaused(false);
    }

    public void Stop()
    {
        if (IsStopped) return;
        IsStopped = true;
        _onFadeComplete = null;
        _mixer.RemoveMixerInput(_panProvider);
    }

    public void StartFade(float targetVolume, float durationSeconds, EaseType ease = EaseType.Linear, Action onComplete = null)
    {
        _fadeStartVolume = _logicalVolume;
        _fadeTargetVolume = Math.Clamp(targetVolume, 0f, 1f);
        _fadeDuration = Math.Max(durationSeconds, 0.001f);
        _fadeEaseType = ease;
        _fadeElapsed = 0f;
        _onFadeComplete = onComplete;
        _fadeActive = true;
    }

    // Called from Unity main thread — only drives logical state and easing curves.
    // Actual volume is applied per-sample inside ThreadSafeVolumeProvider.Read().
    public void Update(float deltaTime)
    {
        if (IsStopped || IsPaused) return;

        if (_fadeActive)
        {
            _fadeElapsed += deltaTime;
            float t = Math.Clamp(_fadeElapsed / _fadeDuration, 0f, 1f);

            float easedT = _fadeEaseType switch
            {
                EaseType.EaseIn    => t * t,
                EaseType.EaseOut   => t * (2f - t),
                EaseType.SmoothStep => t * t * (3f - 2f * t),
                _ => t
            };

            _logicalVolume = _fadeStartVolume + (_fadeTargetVolume - _fadeStartVolume) * easedT;
            
            // Push new target to audio thread — it will smoothly reach it within the next buffer
            float remainingTime = Math.Max(_fadeDuration - _fadeElapsed, 0.05f);
            _volumeProvider.SetVolumeSmooth(_logicalVolume, remainingTime);

            if (_fadeElapsed >= _fadeDuration)
            {
                _fadeActive = false;
                _logicalVolume = _fadeTargetVolume;
                _volumeProvider.SetVolumeImmediate(_fadeTargetVolume); // final snap is safe, already at target
                
                var cb = _onFadeComplete;
                _onFadeComplete = null;
                cb?.Invoke();

                if (_fadeTargetVolume <= 0f && !_loop)
                    Stop();
            }
        }
    }

    private class LoopingSampleProvider : ISampleProvider
    {
        private readonly CachedSoundSampleProvider _source;
        public LoopingSampleProvider(CachedSoundSampleProvider source) => _source = source;
        public WaveFormat WaveFormat => _source.WaveFormat;
        public int Read(float[] buffer, int offset, int count)
        {
            int totalBytesRead = 0;
            while (totalBytesRead < count)
            {
                int bytesRead = _source.Read(buffer, offset + totalBytesRead, count - totalBytesRead);
                if (bytesRead == 0) _source.Reset();
                totalBytesRead += bytesRead;
            }
            return totalBytesRead;
        }
    }
}