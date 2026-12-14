using System;
using DeepSpaceFriendBook;
using UnityEngine;

namespace ProbablyThief;

internal static class TestConfig
{
	private static ConfigEntry<bool> _testMode;

	private static ConfigEntry<bool> _lootWeightPlus100;

	private static ConfigEntry<bool> _eventWeightPlus100;

	internal static bool TestMode
	{
		get
		{
			return _testMode != null && _testMode.Value;
		}
	}

	internal static bool LootWeightPlus100
	{
		get
		{
			return _lootWeightPlus100 != null && _lootWeightPlus100.Value;
		}
	}

	internal static bool EventWeightPlus100
	{
		get
		{
			return _eventWeightPlus100 != null && _eventWeightPlus100.Value;
		}
	}

	internal static void Register()
	{
		try
		{
			ModConfig config = ModConfig.For("probably_thief");
			_testMode = config.Define(
				"test_mode",
				defaultValue: false,
				DSFBApi.Localize("settings.section.probably_thief_test"),
				() => DSFBApi.Localize("settings.probably_thief.test_mode.label"),
				() => DSFBApi.Localize("settings.probably_thief.test_mode.desc"));
			_lootWeightPlus100 = config.Define(
				"loot_weight_plus_100",
				defaultValue: false,
				DSFBApi.Localize("settings.section.probably_thief_test"),
				() => DSFBApi.Localize("settings.probably_thief.loot_weight.label"),
				() => DSFBApi.Localize("settings.probably_thief.loot_weight.desc"));
			if (TestMode)
			{
				Debug.Log("[ProbablyThief] 测试模式已开启：零元购商场无视黑市好感解锁。");
			}
			_eventWeightPlus100 = config.Define(
				"event_weight_plus_100",
				defaultValue: false,
				DSFBApi.Localize("settings.section.probably_thief_test"),
				() => DSFBApi.Localize("settings.probably_thief.event_weight.label"),
				() => DSFBApi.Localize("settings.probably_thief.event_weight.desc"));
			if (LootWeightPlus100)
			{
				Debug.Log("[ProbablyThief] 测试模式：有所收获权重 +100。");
			}
			if (EventWeightPlus100)
			{
				Debug.Log("[ProbablyThief] 测试模式：特殊事件权重 +100。");
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] 注册测试设置失败：" + ex.Message);
		}
	}
}
