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
public class CachedSoundSampleProvider : ISampleProvider
{
    private readonly CachedSound sound;
    private long position;

    public CachedSoundSampleProvider(CachedSound sound)
    {
        this.sound = sound;
    }

    public WaveFormat WaveFormat => sound.WaveFormat;

    public int Read(float[] buffer, int offset, int count)
    {
        var available = sound.AudioData.Length - position;
        var toCopy = Math.Min(available, count);
        Array.Copy(sound.AudioData, position, buffer, offset, toCopy);
        position += toCopy;
        return (int)toCopy;
    }

    public void Reset() => position = 0;
    public bool HasEnded => position >= sound.AudioData.Length;
}