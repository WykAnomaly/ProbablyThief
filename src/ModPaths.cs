using System;
using System.IO;
using UnityEngine;

namespace ProbablyThief;

internal static class ModPaths
{
	private const string ModId = "probably_thief";

	internal static string Folder
	{
		get
		{
			try
			{
				string assemblyFolder = Path.GetDirectoryName(typeof(ModEntry).Assembly.Location);
				if (!string.IsNullOrEmpty(assemblyFolder) && System.IO.Directory.Exists(assemblyFolder) && System.IO.File.Exists(Path.Combine(assemblyFolder, "manifest.xml")))
				{
					return assemblyFolder;
				}
			}
			catch
			{
			}
			try
			{
				LoadedMod mod = ModLoader.Mods.Find((LoadedMod m) => m != null && m.Manifest != null && m.Manifest.ID == ModId);
				if (mod != null && !string.IsNullOrEmpty(mod.FolderPath) && System.IO.Directory.Exists(mod.FolderPath))
				{
					return mod.FolderPath;
				}
			}
			catch
			{
			}
			try
			{
				string fallback = ModHelper.GetModFolder(ModId);
				if (!string.IsNullOrEmpty(fallback) && System.IO.Directory.Exists(fallback))
				{
					return fallback;
				}
			}
			catch
			{
			}
			return Path.Combine(Application.persistentDataPath, "ProbablyThief");
		}
	}
}
