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
public static class Loader
{
    public static void RegisterMods(out Dictionary<string, Mod> mods)
    {
        mods = new();

        string[] modContainers = Directory.GetDirectories(Plugin.MODS_PATH)
            .Union(Directory.GetFiles(Plugin.MODS_PATH, "*.polymod"))
            .Union(Directory.GetFiles(Plugin.MODS_PATH, "*.zip"))
            .ToArray();

        foreach (var modContainer in modContainers)
        {
            Mod.Manifest manifest = null;
            List<Mod.File> files = new();

            // Load mod from directory or zip archive
            if (Directory.Exists(modContainer))
            {
                foreach (var file in Directory.GetFiles(modContainer, "*", SearchOption.AllDirectories))
                {
                    ProcessModFile(
                        Path.GetRelativePath(modContainer, file),
                        File.ReadAllBytes(file),
                        files,
                        ref manifest
                    );
                }
            }

            else
            {
                foreach (var entry in new ZipArchive(File.OpenRead(modContainer)).Entries)
                {
                    ProcessModFile(
                        entry.FullName,
                        entry.ReadBytes(),
                        files,
                        ref manifest
                    );
                }
            }
            if (manifest == null)
            {
                Main.logger.LogError($"Mod manifest not found in {modContainer}");
                continue;
            }
            if (manifest.id == null)
            {
                Main.logger.LogError($"Mod id not found in {modContainer}");
                continue;
            }
            if (!Regex.IsMatch(manifest.id, @"^(?!polytopia$)[a-z_]+$"))
            {
                Main.logger.LogError($"Mod id {manifest.id} is invalid in {modContainer}");
                continue;
            }
            /*if (Main.config.disabledMods.Contains(manifest.id))
            {
                Main.logger.LogInfo($"Mod {manifest.id} is disabled, skipping");
                continue;
            }*/ //it will load disabled mods' sounds too but i dont care klipi fix your shit
            if (manifest.version == null)
            {
                Main.logger.LogError($"Mod version not found in {modContainer}");
                continue;
            }
            if (manifest.authors == null || manifest.authors.Length == 0)
            {
                Main.logger.LogError($"Mod authors not found in {modContainer}");
                continue;
            }
            if (mods.ContainsKey(manifest.id))
            {
                Main.logger.LogError($"Mod {manifest.id} already exists");
                continue;
            }
            mods.Add(manifest.id, new(
                manifest,
                Mod.Status.Success,
                files
            ));
            Main.logger.LogInfo($"Registered mod {manifest.id}");
        }
    }

    private static readonly JsonSerializerOptions manifestJsonOptions = new()
    {
        Converters = { new VersionJson() },
    };

    private static void ProcessModFile(string fullName, byte[] bytes, List<Mod.File> files, ref Mod.Manifest manifest)
    {
        if (fullName == "manifest.json")
        {
            manifest = JsonSerializer.Deserialize<Mod.Manifest>(
                bytes,
                manifestJsonOptions
            );
            return;
        }
        files.Add(new(fullName, bytes));
    }

    public static void LoadMods(ref Dictionary<string, CachedSound> sounds)
    {
        RegisterMods(out var mods);

        foreach (var (id, mod) in mods)
        {
            if (mod.status != Mod.Status.Success) continue;
            foreach (var file in mod.files)
            {
                if (Path.GetExtension(file.name) == ".wav")
                {
                    CachedSound sound = new CachedSound(file.bytes);
                    sound.name = Path.GetFileNameWithoutExtension(file.name);
                    sounds[sound.name] = sound;
                    Main.logger.LogInfo($"Made {sound.name} a CachedSound");
                }
            }
        }
    }
}