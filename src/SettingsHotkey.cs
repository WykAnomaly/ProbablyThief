using System;
using UnityEngine;

namespace ProbablyThief;

/// <summary>F10 打开本 Mod 的设置/调试菜单。</summary>
public sealed class SettingsHotkey : MonoBehaviour
{
	private static bool _created;

	internal static void Create()
	{
		if (_created)
		{
			return;
		}
		_created = true;
		try
		{
			GameObject obj = new GameObject("probably_thief_hotkeys");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			obj.AddComponent<SettingsHotkey>();
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] 无法创建 F10 设置快捷键：" + ex.Message);
		}
	}

	private void Update()
	{
		try
		{
			if (!Input.GetKeyDown(KeyCode.F10))
			{
				return;
			}
			if (StoreUIManager.Instance != null && StoreUIManager.Instance.IsTyping())
			{
				return;
			}
			LoadedMod mod = null;
			foreach (LoadedMod item in ModLoader.Mods)
			{
				if (item != null && item.Manifest != null && string.Equals(item.Manifest.ID, "probably_thief", StringComparison.Ordinal))
				{
					mod = item;
					break;
				}
			}
			if (mod == null)
			{
				Debug.LogWarning("[ProbablyThief] F10 打开设置失败：找不到本 Mod 的 LoadedMod。");
				return;
			}
			ModConfigWindow.Open(mod);
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] F10 打开设置失败：" + ex.Message);
		}
	}
}
