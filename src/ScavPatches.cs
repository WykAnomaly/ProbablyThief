using System;
using System.Collections.Generic;
using System.Reflection;
using DeepSpaceFriendBook;
using HarmonyLib;
using UnityEngine;

namespace ProbablyThief;

internal static class ScavEffects
{
	internal const string Dump = "dumping_ground";
	internal const string Cautious = "night.cautious";
	internal const string Quick = "night.quick";
	internal const string ScrapGold = "night.scrap_gold";
	internal const string ScrapperMachine = "night.scrapper_machine";
	internal const string ScavMaster = "night.scav_master_side";
	internal const string ModuleHunter = "night.module_hunter";
	internal const string JunkCash = "night.junk_cash";

	internal static int Level(string id)
	{
		return CompanionState.LevelAt(Dump, id);
	}

	internal static bool IsMachine(GameItem item)
	{
		return item != null && !string.IsNullOrEmpty(item.identifier) && item.identifier.StartsWith("ruined_machine_", StringComparison.Ordinal);
	}

	internal static bool IsModule(GameItem item)
	{
		return item != null && item.IsGameItemType("MODULE");
	}

	internal static bool IsJunkOrMakeshift(GameItem item)
	{
		return item != null && (item.IsTag("JUNK") || item.IsTag("MAKESHIFT") || item.IsGameItemType("JUNK") || item.IsGameItemType("MAKESHIFT"));
	}
}

[HarmonyPatch(typeof(ScavHelper), nameof(ScavHelper.GetMaxScavAttempts))]
internal static class PatchMaxScavAttempts
{
	internal static void Postfix(ref int __result)
	{
		try
		{
			if (StartingPerk.IsMaimed())
			{
				return;
			}
			int quick = ScavEffects.Level(ScavEffects.Quick);
			int master = ScavEffects.Level(ScavEffects.ScavMaster);
			int cautious = ScavEffects.Level(ScavEffects.Cautious);
			int penalty = cautious > 0 ? Math.Max(0, 3 - cautious) : 0;
			int delta = quick + master - penalty;
			if (delta != 0)
			{
				__result = Mathf.Max(0, __result + delta);
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] 拾荒次数特质失败：" + ex.Message);
		}
	}
}

[HarmonyPatch(typeof(ScavHelper), nameof(ScavHelper.GetMinorWoundChance))]
internal static class PatchMinorWound
{
	internal static void Postfix(ref float __result)
	{
		try
		{
			if (ScavEffects.Level(ScavEffects.Cautious) > 0)
			{
				__result = 0f;
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] 轻微伤特质失败：" + ex.Message);
		}
	}
}

[HarmonyPatch(typeof(ScavHelper), nameof(ScavHelper.GetMajorWoundChance))]
internal static class PatchMajorWound
{
	internal static void Postfix(ref float __result)
	{
		try
		{
			if (ScavEffects.Level(ScavEffects.Cautious) > 0)
			{
				__result = 0f;
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] 重伤特质失败：" + ex.Message);
		}
	}
}

[HarmonyPatch(typeof(ScavHelper), nameof(ScavHelper.SpawnDumpingGroundLoot))]
internal static class PatchJunkChance
{
	internal static bool Prefix(ref GameItem __result)
	{
		try
		{
			int scrapGold = ScavEffects.Level(ScavEffects.ScrapGold);
			int master = ScavEffects.Level(ScavEffects.ScavMaster);
			float traitJunk = -(5f * scrapGold + 10f * master);
			if (traitJunk == 0f)
			{
				return true;
			}
			float eventJunk = AfterhourLocation.Get(ScavEffects.Dump)?.GetModifier("junk_chance") ?? 0f;
			float scale = Mathf.Max(0f, 1f + (eventJunk + traitJunk) / 100f);
			string tableId = LootRegistry.RollGroup("dumpingGroundTG", (string id) => id == "junkTable" ? scale : 1f);
			__result = ItemSpawner.Spawn(tableId);
			return false;
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] 垃圾权重特质失败：" + ex.Message);
			return true;
		}
	}
}

[HarmonyPatch]
internal static class PatchScavengedItems
{
	internal static MethodBase TargetMethod()
	{
		return AccessTools.Method(typeof(ScavHelper), "GetRandomScavengedItem", new Type[] { typeof(GameItem).MakeByRefType() });
	}

	internal static void Postfix(List<GameItem> __result)
	{
		try
		{
			if (__result == null || __result.Count == 0)
			{
				return;
			}
			int originalCount = __result.Count;
			int machineLevel = ScavEffects.Level(ScavEffects.ScrapperMachine);
			int moduleLevel = ScavEffects.Level(ScavEffects.ModuleHunter);
			for (int i = 0; i < originalCount; i++)
			{
				GameItem item = __result[i];
				if (item == null)
				{
					continue;
				}
				if (machineLevel > 0 && ScavEffects.IsMachine(item) && RNG.Roll(5 * machineLevel))
				{
					GameItem extra = ItemSpawner.Spawn(item.identifier);
					if (extra != null)
					{
						__result.Add(extra);
					}
				}
				if (moduleLevel > 0 && ScavEffects.IsModule(item) && RNG.Roll(10 * moduleLevel))
				{
					GameItem extra = ItemSpawner.SpawnFromTable("allModuleTable");
					if (extra == null)
					{
						extra = ItemSpawner.Spawn(item.identifier);
					}
					if (extra != null)
					{
						__result.Add(extra);
					}
				}
			}
			int junkCashLevel = ScavEffects.Level(ScavEffects.JunkCash);
			if (junkCashLevel > 0)
			{
				ConvertJunk(__result, junkCashLevel);
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] 拾荒附加掉落失败：" + ex.Message);
		}
	}

	private static void ConvertJunk(List<GameItem> result, int level)
	{
		long credits = 0L;
		int count = 0;
		for (int i = result.Count - 1; i >= 0; i--)
		{
			GameItem item = result[i];
			if (!ScavEffects.IsJunkOrMakeshift(item))
			{
				continue;
			}
			result.RemoveAt(i);
			long percent = 50L * Math.Max(1, level) + 50L;
			credits += Math.Max(0L, item.unitValue) * percent / 100L;
			count++;
			item.Destroy();
		}
		if (count <= 0)
		{
			return;
		}
		int cash = (int)Math.Min(int.MaxValue, credits);
		PlayerStore.Instance.ModCash(cash);
		string template = Loc.Get("probably_thief.junk_cash");
		if (string.IsNullOrEmpty(template))
		{
			template = "Junk converted: {0} item(s), {1} credits.";
		}
		if (StoreUIManager.Instance != null)
		{
			StoreUIManager.Instance.Notify(string.Format(template, count, cash));
		}
	}
}
