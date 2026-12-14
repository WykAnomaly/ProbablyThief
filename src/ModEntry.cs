using System;
using System.Collections.Generic;
using DeepSpaceFriendBook;
using HarmonyLib;
using UnityEngine;

namespace ProbablyThief;

public class ModEntry : IMod
{
	public void Init(ModManifest manifest)
	{
		try
		{
			Loc.Load();
			LootCatalog.Load();
			TestConfig.Register();
			SettingsHotkey.Create();
			AfterhourLocation.Register(new ZeroDollarMallLocation());
			CompanionState.Install();
			BuffPanel.Install();
			new Harmony("probably_thief").PatchAll(typeof(ModEntry).Assembly);
			Debug.Log("[ProbablyThief] 夜间拾荒特质已加载（依赖 deep_space_friend_book）。");
		}
		catch (Exception ex)
		{
			Debug.LogError("[ProbablyThief] 初始化失败：" + ex);
		}
	}

	public void OnEnable()
	{
	}

	public void OnDisable()
	{
	}
}
