using System;
using System.Collections.Generic;
using DeepSpaceFriendBook;
using HarmonyLib;
using UnityEngine;

namespace ProbablyThief;

/// <summary>
/// 零元购商场：一个地点、五个子目标、警戒值、行动与战利品。
/// 底部物品栏由 MapUIManager 在 UsesAfterhourBag=true 时自动显示，
/// 和原版垃圾填埋场完全一致。
/// </summary>
internal sealed partial class ZeroDollarMallLocation : AfterhourLocation
{
	private enum Stage
	{
		Select,
		Detail,
		Action,
		Event,
		EventResult
	}

	private const string LocationId = "zero_dollar_mall";
	private const float BaseAlertGain = 10f;
	private const float AlertGrowth = 3f;
	private const int Fine = 100;
	private const int ReputationLoss = 5;

	private Stage _stage;
	private string _selectedId;
	private float _alert;
	private int _actionCount;
	private string _result;
	private CustomUIWindow _window;

	private readonly List<GameItem> _haul = new List<GameItem>();

	public override string Id => "zero_dollar_mall";

	public override string Source => "probably_thief";

	public override string ImageKey => "probably_thief:zero_dollar_mall";

	public override string BackgroundKey => "probably_thief:zero_dollar_mall";

	public override string AmbienceId => "";

	public override bool UsesAfterhourBag => true;

	public override GameObject PanelObject
	{
		get
		{
			EnsureWindow();
			return _window != null ? _window.root : null;
		}
	}

	public override string GetTitle()
	{
		return Text("probably_thief.location.mall.name");
	}

	public override string GetPanelTitle()
	{
		return GetTitle();
	}

	public override bool IsDiscovered()
	{
		return TestConfig.TestMode || HasBlackMarketRegular();
	}

	public override void Arrive()
	{
		_stage = Stage.Select;
		_selectedId = "";
		_alert = 0f;
		_actionCount = 0;
		_result = "";
		_haul.Clear();
		ResetEventRun();
		CloseWindow();
		EnsureWindow();
	}

	public override void Leave()
	{
		_haul.Clear();
		ClearPendingEventItems();
		_result = "";
		CloseWindow();
	}

	public override void BuildPanel(CustomUIBuilder builder)
	{
		_window = builder.Handle;
		builder.SetSize(640f, PanelHeight());
		builder.SetPosition(new Vector2(0f, 80f));
		Build(builder);
	}

	private static void SetStageBackground(string areaId)
	{
		MapUIManager manager = MapUIManager.Instance;
		if (manager == null || CustomUIManager.Instance == null)
		{
			return;
		}
		string key = string.IsNullOrEmpty(areaId) ? "probably_thief:zero_dollar_mall" : "probably_thief:" + areaId;
		Sprite sprite = CustomUIManager.Instance.GetSprite(key, quiet: true);
		if (sprite == null)
		{
			return;
		}
		SpriteRenderer stage = MapStagePatch.Stage;
		if (stage == null)
		{
			return;
		}
		stage.sprite = sprite;
		stage.sortingOrder = 20;
		stage.gameObject.SetActive(true);
	}

	private void EnsureWindow()
	{
		if (_window != null && _window.IsAlive)
		{
			return;
		}
		if (CustomUIManager.Instance == null)
		{
			return;
		}
		CustomUIBuilder builder = CustomUIManager.Instance.CreateWindow("probably_thief_zero_dollar", GetPanelTitle(), "meta", null, CustomUIManager.Style.Game);
		builder.SetSize(640f, PanelHeight()).SetPosition(new Vector2(0f, 80f)).SetCloseOnEscape(false).SetDraggable(true);
		if (builder.Handle.frame != null && builder.Handle.frame.closeButton != null)
		{
			builder.Handle.frame.closeButton.gameObject.SetActive(false);
		}
		_window = builder.Handle;
		Build(builder);
		ConfirmationSkin.Apply(_window);
		builder.Show();
	}

	private void CloseWindow()
	{
		if (_window != null && _window.IsAlive)
		{
			_window.Close();
		}
		_window = null;
	}

	private float PanelHeight()
	{
		switch (_stage)
		{
		case Stage.Detail:
			return 520f;
		case Stage.Action:
			return 360f;
		case Stage.Event:
			return 520f;
		case Stage.EventResult:
			return 360f;
		default:
			return 420f;
		}
	}

	private void Build(CustomUIBuilder builder)
	{
		switch (_stage)
		{
		case Stage.Detail:
			BuildDetail(builder);
			break;
		case Stage.Action:
			BuildAction(builder);
			break;
		case Stage.Event:
			BuildEvent(builder);
			break;
		case Stage.EventResult:
			BuildEventResult(builder);
			break;
		default:
			BuildSelect(builder);
			break;
		}
	}

	private void BuildSelect(CustomUIBuilder builder)
	{
		builder.AddHeader(Text("probably_thief.ui.select_target"));
		builder.AddLabel(Text("probably_thief.location.mall.desc"));
		builder.AddSpace(8f);
		foreach (LootLocationDef location in LootCatalog.AllLocations())
		{
			LootLocationDef captured = location;
			builder.AddButton(NameOrId(captured.NameKey, captured.Id), delegate
			{
				_selectedId = captured.Id;
				_stage = Stage.Detail;
				_alert = 0f;
				_actionCount = 0;
				_result = "";
				ResetEventRun();
				SetStageBackground(captured.Id);
				Rebuild();
			});
		}
		builder.AddSpace(8f);
		builder.AddButton(Text("probably_thief.ui.leave"), delegate
		{
			MapUIManager.Instance.Return();
		});
	}

	private void BuildDetail(CustomUIBuilder builder)
	{
		LootLocationDef location = LootCatalog.GetLocation(_selectedId);
		if (location == null)
		{
			_stage = Stage.Select;
			BuildSelect(builder);
			return;
		}
		builder.AddHeader(NameOrId(location.NameKey, location.Id));
		builder.AddLabel(Loc.Get(location.DescriptionKey));
		builder.AddLabel(Text("probably_thief.loot.available"));
		foreach (LootCatalog.LootLine line in LootCatalog.GetLootLines(location.Id))
		{
			builder.AddLabel(line.TableName + "（" + line.Richness + "）");
			Color color;
			if (ColorUtility.TryParseHtmlString(line.Color, out color))
			{
				builder.Last.SetTextColor(color);
			}
		}
		builder.AddSpace(8f);
		builder.AddButton(Text("probably_thief.ui.start"), delegate
		{
			_stage = Stage.Action;
			_alert = 0f;
			_actionCount = 0;
			_result = "";
			ResetEventRun();
			Rebuild();
		});
		builder.AddButton(Text("probably_thief.ui.back"), delegate
		{
			_stage = Stage.Select;
			SetStageBackground("");
			Rebuild();
		});
	}

	private void BuildAction(CustomUIBuilder builder)
	{
		LootLocationDef location = LootCatalog.GetLocation(_selectedId);
		if (location == null)
		{
			_stage = Stage.Select;
			BuildSelect(builder);
			return;
		}
		builder.AddHeader(NameOrId(location.NameKey, location.Id));
		builder.AddLabel(string.Format(Text("probably_thief.ui.alert"), Mathf.FloorToInt(_alert)));
		builder.AddLabel(string.Format(Text("probably_thief.ui.alert_next"), NextActionAlertGain().ToString("F1")));
		float lootWeight;
		float eventWeight;
		float totalWeight;
		GetWeights(out lootWeight, out eventWeight, out totalWeight);
		builder.AddLabel(string.Format(Text("probably_thief.ui.loot_chance"), (lootWeight / totalWeight * 100f).ToString("F1")));
		builder.AddLabel(string.Format(Text("probably_thief.ui.event_chance"), (eventWeight / totalWeight * 100f).ToString("F1")));
		if (!string.IsNullOrEmpty(_result))
		{
			builder.AddLabel(_result);
		}
		builder.AddSpace(8f);
		builder.AddButton(Text("probably_thief.ui.action"), PerformAction);
		builder.AddButton(Text("probably_thief.ui.retreat"), delegate
		{
			MapUIManager.Instance.Return();
		});
	}

	private float NextActionAlertGain()
	{
		float gain = BaseAlertGain + AlertGrowth * _actionCount;
		int shadowHand = TraitLevel("night.shadow_hand");
		int masterThief = TraitLevel("night.master_thief");
		float reduction = 0.15f * shadowHand + 0.10f * masterThief + 0.15f * _disguiseStacks;
		if (_reckless)
		{
			reduction -= 0.20f;
		}
		return gain * Mathf.Clamp(1f - reduction, 0.2f, 1f);
	}

	private void GetWeights(out float lootWeight, out float eventWeight, out float totalWeight)
	{
		lootWeight = 5f + (TestConfig.LootWeightPlus100 ? 100f : 0f) + (_reckless ? 1f : 0f);
		eventWeight = 4f + (TestConfig.EventWeightPlus100 ? 100f : 0f);
		float nothingWeight = 1f;
		int habitual = TraitLevel("night.habitual");
		int masterThief = TraitLevel("night.master_thief");
		// +3% 旧描述对应权重 +0.3，+4% 对应 +0.4；只加有所收获，不回收其他权重。
		lootWeight += habitual * 0.3f + masterThief * 0.4f;
		totalWeight = lootWeight + eventWeight + nothingWeight;
	}

	private static int TraitLevel(string traitId)
	{
		return CompanionState.LevelAt(LocationId, traitId);
	}

	private void PerformAction()
	{
		if (_stage != Stage.Action)
		{
			return;
		}
		LootLocationDef location = LootCatalog.GetLocation(_selectedId);
		if (location == null)
		{
			return;
		}
		float gain = NextActionAlertGain();
		int shadowHand = TraitLevel("night.shadow_hand");
		int masterThief = TraitLevel("night.master_thief");
		_actionCount++;
		Debug.Log("[ProbablyThief] 行动 " + _actionCount + "：警戒 +" + gain + "，无影手 Lv" + shadowHand + "，神偷 Lv" + masterThief + "，伪装 " + _disguiseStacks + "，权重加成=" + TestConfig.LootWeightPlus100);
		if (AddAlert(gain))
		{
			return;
		}
		float lootWeight;
		float eventWeight;
		float totalWeight;
		GetWeights(out lootWeight, out eventWeight, out totalWeight);
		float roll = RNG.GetRandomFloat(0f, totalWeight);
		if (roll < lootWeight)
		{
			Debug.Log("[ProbablyThief] 行动结果：有所收获（权重 " + lootWeight + "/" + totalWeight + "）");
			TakeLoot(location);
		}
		else if (roll < lootWeight + eventWeight)
		{
			Debug.Log("[ProbablyThief] 行动结果：特殊事件");
			StartEvent(location);
			return;
		}
		else
		{
			Debug.Log("[ProbablyThief] 行动结果：一无所获");
			_result = Text("probably_thief.ui.result_none");
		}
		Rebuild();
	}

	private void TakeLoot(LootLocationDef location)
	{
		GameItem item = LootCatalog.RollItem(location.GroupId);
		if (item == null)
		{
			_result = Text("probably_thief.ui.result_none");
			return;
		}
		int fixer = TraitLevel("night.fixer");
		int heat = Mathf.Max(0, 100 - fixer * 15);
		StolenHelper.InitStolenItem(item, heat);
		// 和原版拾荒一致：直接放进 afterhourInventory（“地面”）。
		// 玩家自己捡进背包/口袋；离开时地面剩余物由 MapUIManager 销毁。
		int remaining = GraphUtils.TryAcceptAll(EmporiumEntry.Instance.afterhourInventory, item);
		Debug.Log("[ProbablyThief] 战利品放到地面：" + item.identifier + "，热度 " + heat + "，剩余未放入 " + remaining + " / " + item.unitCount);
		_haul.Add(item);
		int greatThief = TraitLevel("night.great_thief");
		if (greatThief > 0 && RNG.Roll(greatThief * 10))
		{
			SpawnCopy(item, heat, "大盗 Lv" + greatThief);
		}
		int musicLover = TraitLevel("night.music_lover");
		if (musicLover > 0 && item.IsTag("CASSETTE_TAG") && RNG.Roll(musicLover * 18))
		{
			SpawnCopy(item, heat, "音乐爱好者 Lv" + musicLover);
		}
		_result = string.Format(Text("probably_thief.ui.result_loot"), item.name);
	}

	private LootEventDef PickEvent(LootLocationDef location)
	{
		if (location.Events == null || location.Events.Count == 0)
		{
			return null;
		}
		float total = 0f;
		foreach (LootEventLink link in location.Events)
		{
			total += Math.Max(0f, link.Weight);
		}
		if (total <= 0f)
		{
			return null;
		}
		float roll = RNG.GetRandomFloat(0f, total);
		foreach (LootEventLink link in location.Events)
		{
			roll -= link.Weight;
			if (roll <= 0f)
			{
				return LootCatalog.GetEvent(link.EventId);
			}
		}
		return LootCatalog.GetEvent(location.Events[location.Events.Count - 1].EventId);
	}

	private void SpawnCopy(GameItem source, int heat, string reason)
	{
		if (source == null)
		{
			return;
		}
		GameItem copy = ItemSpawner.Spawn(source.identifier);
		if (copy == null)
		{
			return;
		}
		StolenHelper.InitStolenItem(copy, heat);
		int remaining = GraphUtils.TryAcceptAll(EmporiumEntry.Instance.afterhourInventory, copy);
		_haul.Add(copy);
		Debug.Log("[ProbablyThief] " + reason + " 复制 " + source.identifier + "，剩余未放入 " + remaining);
	}

	private void Caught()
	{
		int cash = Math.Max(0, PlayerStore.Instance.GetCash());
		int fine = Math.Min(Fine, cash);
		if (fine > 0)
		{
			PlayerStore.Instance.ModCash(-fine);
		}
		string faction = FactionOfRegion(LootCatalog.GetLocation(_selectedId)?.Region);
		StoreReputation rep = StoreReputation.GetStoreReputation(faction);
		int before = rep != null ? rep.GetReputation() : 0;
		StoreReputation.ModReputation(faction, -ReputationLoss);
		int after = rep != null ? rep.GetReputation() : 0;
		long crimeValue = 0L;
		foreach (GameItem item in _haul)
		{
			if (item != null)
			{
				crimeValue += Math.Max(0L, item.unitValue);
			}
		}
		int crimeAmount = (int)Math.Min(int.MaxValue, crimeValue);
		if (crimeAmount > 0)
		{
			PlayerStore.Instance.secData.CommitCrime(SecData.FENCING, crimeAmount);
		}
		Debug.Log("[ProbablyThief] 被抓：罚款 " + fine + "，声望 " + faction + " " + before + " -> " + after + "，没收 " + _haul.Count + " 件，销赃罪证 +" + crimeAmount);
		foreach (GameItem item in _haul)
		{
			if (item != null)
			{
				item.Destroy();
			}
		}
		_haul.Clear();
		ClearPendingEventItems();
		_alert = 100f;
		string message = string.Format(Text("probably_thief.ui.caught"), fine, ReputationLoss);
		StoreUIManager.Instance.Notify(message);
		MapUIManager.Instance.Return();
	}

	private static string FactionOfRegion(string region)
	{
		switch (region)
		{
		case "UPPER_LEVEL":
			return "FACTION_UPPER_LEVEL";
		case "SECURITY":
			return "FACTION_SECURITY";
		default:
			return "FACTION_LOWER_LEVEL";
		}
	}

	private void Rebuild()
	{
		if (_window == null || !_window.IsAlive || CustomUIManager.Instance == null)
		{
			return;
		}
		CustomUIBuilder.ClearContainer(_window.ContentRoot);
		_window.SetSize(640f, PanelHeight());
		CustomUIBuilder builder = new CustomUIBuilder(CustomUIManager.Instance, _window);
		Build(builder);
		ConfirmationSkin.Apply(_window);
	}

	private static bool HasBlackMarketRegular()
	{
		try
		{
			foreach (ProfileView profile in DSFBApi.GetProfiles())
			{
				if (profile != null && profile.Favor >= 30 && profile.Faction == "FACTION_BLACK_MARKET")
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static string Text(string key)
	{
		return Loc.Get(key);
	}

	private static string NameOrId(string key, string id)
	{
		string text = Loc.Get(key);
		return string.IsNullOrEmpty(text) ? id : text;
	}
}


[HarmonyPatch(typeof(MapUIManager), "ShowStage")]
internal static class MapStagePatch
{
	internal static SpriteRenderer Stage;

	private static void Postfix(SpriteRenderer ___stage)
	{
		Stage = ___stage;
	}
}
