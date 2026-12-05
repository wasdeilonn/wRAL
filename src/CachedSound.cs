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

public class CachedSound
{
    public string name;
    public float[] AudioData { get; private set; }
    public WaveFormat WaveFormat { get; private set; }

    /// <summary>
    /// Load from a file path
    /// </summary>
    public CachedSound(string fileName)
    {
        using var reader = new AudioFileReader(fileName);
        var resampler = GetResampledProvider(reader); 
        LoadFromProvider(resampler);
    }

    /// <summary>
    /// Load from raw file bytes. Supports WAV and MP3.
    /// </summary>
    public CachedSound(byte[] fileBytes)
    {
        using var stream = new MemoryStream(fileBytes);
        WaveStream reader = null;

        try
        {
            reader = new WaveFileReader(stream);
        }
        catch
        {
            stream.Position = 0;
            try 
            { 
                reader = new Mp3FileReader(stream); 
            }
            catch 
            { 
                throw new InvalidDataException("CachedSound: Bytes are not valid WAV or MP3."); 
            }
        }

        using (reader)
        {
            var resampler = GetResampledProvider(reader.ToSampleProvider());
            LoadFromProvider(resampler);
        }
    }

    /// <summary>
    /// Helper to ensure all sounds enter the engine as 44.1kHz Stereo
    /// </summary>
    private ISampleProvider GetResampledProvider(ISampleProvider input)
    {
        ISampleProvider output = input;

        if (output.WaveFormat.SampleRate != 44100)
        {
            output = new WdlResamplingSampleProvider(output, 44100);
        }

        if (output.WaveFormat.Channels == 1)
        {
            output = output.ToStereo();
        }

        return output;
    }

    private void LoadFromProvider(ISampleProvider provider)
    {
        WaveFormat = provider.WaveFormat;
        var wholeFile = new List<float>();
        
        var buffer = new float[WaveFormat.SampleRate * WaveFormat.Channels];
        int read;

        while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (int i = 0; i < read; i++)
            {
                wholeFile.Add(buffer[i]);
            }
        }

        AudioData = wholeFile.ToArray();
    }
}