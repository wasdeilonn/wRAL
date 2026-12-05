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
public class StereoPanProvider : ISampleProvider
{
    private readonly ISampleProvider source;
    private float pan;

    public StereoPanProvider(ISampleProvider source)
    {
        if (source.WaveFormat.Channels != 2)
            throw new System.ArgumentException("StereoPanProvider requires a Stereo input.");
            
        this.source = source;
    }

    public float Pan
    {
        get => pan;
        set => pan = Mathf.Clamp(value, -1f, 1f);
    }

    public WaveFormat WaveFormat => source.WaveFormat;

    public int Read(float[] buffer, int offset, int count)
    {
        int samplesRead = source.Read(buffer, offset, count);

        if (pan == 0.0f) return samplesRead;

        float leftMult = (pan <= 0) ? 1f : (1f - pan);
        float rightMult = (pan >= 0) ? 1f : (1f + pan);

        for (int i = 0; i < samplesRead; i += 2)
        {
            buffer[offset + i] *= leftMult;
            buffer[offset + i + 1] *= rightMult;
        }

        return samplesRead;
    }
}