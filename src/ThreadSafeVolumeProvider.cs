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
public class ThreadSafeVolumeProvider : ISampleProvider
{
    private readonly ISampleProvider _source;
    
    // Written from any thread, read from audio thread
    private volatile float _targetVolume = 1f;
    private volatile float _currentVolume = 1f;
    private volatile float _smoothingRate = 0f; // samples per unit change, 0 = instant
    private volatile bool _paused = false;

    public void SetPaused(bool paused) => _paused = paused;

    
    public ThreadSafeVolumeProvider(ISampleProvider source, float initialVolume = 1f)
    {
        _source = source;
        _targetVolume = initialVolume;
        _currentVolume = initialVolume;
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    /// <summary>
    /// Set volume instantly (no smoothing). Safe to call from any thread.
    /// </summary>
    public void SetVolumeImmediate(float volume)
    {
        float v = Math.Clamp(volume, 0f, 1f);
        _targetVolume = v;
        _currentVolume = v;
    }

    /// <summary>
    /// Start a smooth fade to target over durationSeconds. Safe to call from any thread.
    /// </summary>
    public void SetVolumeSmooth(float targetVolume, float durationSeconds)
    {
        _targetVolume = Math.Clamp(targetVolume, 0f, 1f);
        
        if (durationSeconds <= 0f)
        {
            _currentVolume = _targetVolume;
            _smoothingRate = 0f;
            return;
        }
        
        // How many samples to reach target
        int totalSamples = (int)(durationSeconds * WaveFormat.SampleRate * WaveFormat.Channels);
        float delta = Math.Abs(_targetVolume - _currentVolume);
        _smoothingRate = totalSamples > 0 ? delta / totalSamples : 0f;
    }

    public int Read(float[] buffer, int offset, int count)
    {
        if (_paused)
        {
            // Write silence, don't read from source (position preserved)
            Array.Clear(buffer, offset, count);
            return count;
        }

        int samplesRead = _source.Read(buffer, offset, count);
        
        float current = _currentVolume;
        float target = _targetVolume;
        float rate = _smoothingRate;

        for (int i = 0; i < samplesRead; i++)
        {
            // Interpolate toward target one sample at a time — no jumps, no clicks
            if (current != target)
            {
                if (rate <= 0f)
                {
                    current = target;
                }
                else if (current < target)
                {
                    current = Math.Min(current + rate, target);
                }
                else
                {
                    current = Math.Max(current - rate, target);
                }
            }
            
            buffer[offset + i] *= current;
        }
        
        _currentVolume = current;
        return samplesRead;
    }
}