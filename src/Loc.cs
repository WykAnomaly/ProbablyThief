using System;
using System.IO;
using DeepSpaceFriendBook;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ProbablyThief;

internal static class Loc
{
	private static bool _loaded;

	internal static void Load()
	{
		if (_loaded)
		{
			return;
		}
		_loaded = true;
		try
		{
			string folder = ModPaths.Folder;
			string locFolder = Path.Combine(folder, "Localization");
			if (!System.IO.Directory.Exists(locFolder))
			{
				Debug.LogWarning("[ProbablyThief] 找不到 Localization 目录：" + locFolder);
				return;
			}
			int count = 0;
			foreach (string path in System.IO.Directory.GetFiles(locFolder, "*.json", SearchOption.TopDirectoryOnly))
			{
				JObject root;
				try
				{
					root = JObject.Parse(File.ReadAllText(path));
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[ProbablyThief] 本地化文件无效：" + path + "：" + ex.Message);
					continue;
				}
				JArray entries = root["entries"] as JArray;
				if (entries == null)
				{
					continue;
				}
				foreach (JToken token in entries)
				{
					if (!(token is JObject obj))
					{
						continue;
					}
					string id = obj.Value<string>("id") ?? "";
					if (string.IsNullOrEmpty(id))
					{
						continue;
					}
					DSFBApi.RegisterLocalization(id, obj.Value<string>("zh") ?? "", obj.Value<string>("en") ?? "");
					count++;
				}
			}
			Debug.Log("[ProbablyThief] 本地化已加载：" + count + " 条。");
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] 读取本地化失败：" + ex.Message);
		}
	}

	internal static void RegisterText(string id, string zh, string en)
	{
		if (!string.IsNullOrEmpty(id))
		{
			DSFBApi.RegisterLocalization(id, zh ?? "", string.IsNullOrEmpty(en) ? (zh ?? "") : en);
		}
	}

	internal static string Get(string id)
	{
		string text = DSFBApi.Localize(id);
		return string.Equals(text, id, StringComparison.Ordinal) ? "" : text;
	}
}
