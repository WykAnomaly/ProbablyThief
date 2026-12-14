using System;
using System.Collections.Generic;
using DeepSpaceFriendBook;
using UnityEngine;

namespace ProbablyThief;

internal sealed partial class ZeroDollarMallLocation
{
	private const string StolenGoodsCrime = SecData.FENCING;

	private LootEventDef _event;
	private string _eventMessage = "";
	private int _eventAttempts;
	private bool _reckless;
	private int _disguiseStacks;
	private readonly List<GameItem> _eventItems = new List<GameItem>();

	private void ResetEventRun()
	{
		_reckless = false;
		_disguiseStacks = 0;
		_event = null;
		_eventMessage = "";
		_eventAttempts = 0;
		ClearPendingEventItems();
	}

	private void ClearPendingEventItems()
	{
		foreach (GameItem item in _eventItems)
		{
			if (item != null)
			{
				item.Destroy();
			}
		}
		_eventItems.Clear();
	}

	private bool AddAlert(float delta)
	{
		_alert += delta;
		Debug.Log("[ProbablyThief] 警戒变化 +" + delta + "，当前 " + _alert);
		if (_alert >= 100f)
		{
			Caught();
			return true;
		}
		return false;
	}

	private bool CanPay(int amount)
	{
		return PlayerStore.Instance != null && PlayerStore.Instance.GetCash() >= amount;
	}

	private bool Pay(int amount)
	{
		if (!CanPay(amount))
		{
			return false;
		}
		PlayerStore.Instance.ModCash(-amount);
		return true;
	}

	private int EventHeat()
	{
		return Mathf.Max(0, 100 - TraitLevel("night.fixer") * 15);
	}

	private void StartEvent(LootLocationDef location)
	{
		_event = PickEvent(location);
		_eventMessage = "";
		_eventAttempts = 0;
		ClearPendingEventItems();
		if (_event == null)
		{
			_result = Text("probably_thief.ui.result_none");
			_stage = Stage.Action;
			Rebuild();
			return;
		}
		string eventId = _event.Id;
		if (eventId == "take_or_leave")
		{
			GameItem item = LootCatalog.RollItem(location.GroupId);
			if (item != null)
			{
				_eventItems.Add(item);
			}
		}
		else if (eventId == "windfall")
		{
			for (int i = 0; i < 3; i++)
			{
				GameItem item = LootCatalog.RollItem(location.GroupId);
				if (item != null)
				{
					_eventItems.Add(item);
				}
			}
			if (_eventItems.Count == 0)
			{
				_result = Text("probably_thief.event.result.no_effect");
				_stage = Stage.EventResult;
				Rebuild();
				return;
			}
		}
		else if (eventId == "disguise")
		{
			_disguiseStacks++;
			_result = string.Format(Text("probably_thief.event.disguise.result"), _disguiseStacks * 15);
			_stage = Stage.EventResult;
			Rebuild();
			return;
		}
		else if (eventId == "lie_low")
		{
			int amount = RNG.GetRandomInt(10, 30);
			_alert = Mathf.Max(0f, _alert - amount);
			_result = string.Format(Text("probably_thief.event.lie_low.result"), amount);
			_stage = Stage.EventResult;
			Rebuild();
			return;
		}
		_stage = Stage.Event;
		Rebuild();
	}

	private void BuildEvent(CustomUIBuilder builder)
	{
		builder.AddHeader(EventName());
		builder.AddLabel(EventDescription());
		if (_event.Id == "take_or_leave")
		{
			int alertChance = Mathf.Min(70, 30 + _eventAttempts * 10);
			builder.AddLabel(string.Format(Text("probably_thief.event.take_or_leave.chance"), alertChance));
			if (!string.IsNullOrEmpty(_eventMessage))
			{
				builder.AddLabel(_eventMessage);
			}
		}
		if (_event.Id == "windfall")
		{
			for (int i = 0; i < _eventItems.Count; i++)
			{
				GameItem item = _eventItems[i];
				if (item == null)
				{
					continue;
				}
				int captured = i;
				builder.AddButton(string.Format(Text("probably_thief.event.windfall.take"), item.name), delegate
				{
					ChooseEvent("take" + captured);
				});
			}
		}
		bool canPay = CanPay(50);
		foreach (LootEventChoice choice in _event.Choices)
		{
			if (choice == null)
			{
				continue;
			}
			if (_event.Id == "windfall" && choice.Id == "take")
			{
				continue;
			}
			string choiceId = choice.Id;
			string label = ChoiceLabel(choice);
			builder.AddButton(label, delegate
			{
				ChooseEvent(choiceId);
			});
			if (!canPay && IsPaidChoice(choiceId))
			{
				builder.Last.SetInteractable(false);
			}
		}
	}

	private void BuildEventResult(CustomUIBuilder builder)
	{
		builder.AddHeader(EventName());
		builder.AddLabel(_result);
		builder.AddButton(Text("probably_thief.event.continue"), delegate
		{
			ClearPendingEventItems();
			_eventMessage = "";
			_stage = Stage.Action;
			Rebuild();
		});
	}

	private string EventName()
	{
		string name = _event != null ? Loc.Get(_event.NameKey) : "";
		return string.IsNullOrEmpty(name) ? Text("probably_thief.ui.event_empty") : name;
	}

	private string EventDescription()
	{
		if (_event == null)
		{
			return "";
		}
		string key = _event.DescriptionKey;
		switch (_event.Id)
		{
		case "take_or_leave":
			return string.Format(Loc.Get(key), _eventItems.Count > 0 && _eventItems[0] != null ? _eventItems[0].name : "");
		case "windfall":
		{
			string[] names = new string[3];
			for (int i = 0; i < 3; i++)
			{
				names[i] = i < _eventItems.Count && _eventItems[i] != null ? _eventItems[i].name : "";
			}
			return string.Format(Loc.Get(key), names[0], names[1], names[2]);
		}
		default:
			return Loc.Get(key);
		}
	}

	private string ChoiceLabel(LootEventChoice choice)
	{
		if (_event != null && _event.Id == "take_or_leave" && choice.Id == "try" && _eventAttempts > 0)
		{
			string retry = Loc.Get("probably_thief.event.take_or_leave.retry");
			if (!string.IsNullOrEmpty(retry))
			{
				return retry;
			}
		}
		string label = Loc.Get(choice.LabelKey);
		return string.IsNullOrEmpty(label) ? choice.Id : label;
	}

	private static bool IsPaidChoice(string choiceId)
	{
		return choiceId == "pay" || choiceId == "pay_half" || choiceId == "pay_reset";
	}

	private void ChooseEvent(string choiceId)
	{
		if (_event == null)
		{
			return;
		}
		switch (_event.Id)
		{
		case "reckless":
			if (choiceId == "yes")
			{
				_reckless = true;
				ShowEventResult(Text("probably_thief.event.reckless.yes_result"));
			}
			else
			{
				ShowEventResult(Text("probably_thief.event.result.no_effect"));
			}
			break;
		case "take_or_leave":
			if (choiceId == "try")
			{
				TryTakeOrLeave();
			}
			else
			{
				ClearPendingEventItems();
				ShowEventResult(Text("probably_thief.event.result.no_effect"));
			}
			break;
		case "windfall":
			ChooseWindfall(choiceId);
			break;
		case "lazy_guard":
			ChooseLazyGuard(choiceId);
			break;
		case "toll":
			ChooseToll(choiceId);
			break;
		}
	}

	private void TryTakeOrLeave()
	{
		if (_eventItems.Count == 0 || _eventItems[0] == null)
		{
			ShowEventResult(Text("probably_thief.event.result.no_effect"));
			return;
		}
		GameItem item = _eventItems[0];
		int alertChance = Mathf.Min(70, 30 + _eventAttempts * 10);
		float roll = RNG.GetRandomFloat(0f, 100f);
		if (roll < 30f)
		{
			AddEventItemToGround(item);
			_eventItems.Clear();
			ShowEventResult(string.Format(Text("probably_thief.event.take_or_leave.success"), item.name));
			return;
		}
		if (roll < 30f + alertChance)
		{
			_eventAttempts++;
			if (AddAlert(20f))
			{
				return;
			}
			ShowEventResult(string.Format(Text("probably_thief.event.take_or_leave.alert"), 20));
			return;
		}
		_eventAttempts++;
		_eventMessage = string.Format(Text("probably_thief.event.take_or_leave.nothing"), Mathf.Min(70, 30 + _eventAttempts * 10));
		Rebuild();
	}

	private void ChooseWindfall(string choiceId)
	{
		if (choiceId == "take_all")
		{
			long totalValue = 0L;
			foreach (GameItem item in new List<GameItem>(_eventItems))
			{
				if (item == null)
				{
					continue;
				}
				totalValue += Math.Max(0L, item.unitValue);
				AddEventItemToGround(item);
			}
			_eventItems.Clear();
			int crimeValue = (int)Math.Min(int.MaxValue, totalValue);
			PlayerStore.Instance.secData.CommitCrime(StolenGoodsCrime, crimeValue);
			StoreReputation.ModReputation("FACTION_BLACK_MARKET", -5);
			ShowEventResult(string.Format(Text("probably_thief.event.windfall.take_all_result"), crimeValue, 5));
			return;
		}
		if (choiceId.StartsWith("take", StringComparison.Ordinal))
		{
			int index;
			if (int.TryParse(choiceId.Substring(4), out index) && index >= 0 && index < _eventItems.Count)
			{
				GameItem selected = _eventItems[index];
				_eventItems.RemoveAt(index);
				ClearPendingEventItems();
				if (selected != null)
				{
					AddEventItemToGround(selected);
					ShowEventResult(string.Format(Text("probably_thief.event.windfall.take_result"), selected.name));
					return;
				}
			}
		}
		ClearPendingEventItems();
		ShowEventResult(Text("probably_thief.event.result.no_effect"));
	}

	private void ChooseLazyGuard(string choiceId)
	{
		if (choiceId == "pay_half" || choiceId == "pay_reset")
		{
			if (!Pay(50))
			{
				return;
			}
			if (choiceId == "pay_half")
			{
				_alert *= 0.5f;
				ShowEventResult(Text("probably_thief.event.lazy_guard.pay_half_result"));
			}
			else
			{
				_actionCount = 0;
				ShowEventResult(Text("probably_thief.event.lazy_guard.pay_reset_result"));
			}
			return;
		}
		ShowEventResult(Text("probably_thief.event.result.no_effect"));
	}

	private void ChooseToll(string choiceId)
	{
		if (choiceId == "pay")
		{
			if (Pay(50))
			{
				ShowEventResult(Text("probably_thief.event.toll.pay_result"));
			}
			return;
		}
		int amount = RNG.GetRandomInt(10, 30);
		if (AddAlert(amount))
		{
			return;
		}
		ShowEventResult(string.Format(Text("probably_thief.event.toll.refuse_result"), amount));
	}

	private void ShowEventResult(string text)
	{
		_result = text;
		_stage = Stage.EventResult;
		Rebuild();
	}

	private void AddEventItemToGround(GameItem item)
	{
		if (item == null)
		{
			return;
		}
		int heat = EventHeat();
		StolenHelper.InitStolenItem(item, heat);
		int remaining = GraphUtils.TryAcceptAll(EmporiumEntry.Instance.afterhourInventory, item);
		_haul.Add(item);
		Debug.Log("[ProbablyThief] 事件物品放到地面：" + item.identifier + "，热度 " + heat + "，剩余 " + remaining);
	}

	private void SpawnExtraLoot(LootLocationDef location, int heat)
	{
		GameItem item = LootCatalog.RollItem(location.GroupId);
		if (item == null)
		{
			return;
		}
		StolenHelper.InitStolenItem(item, heat);
		int remaining = GraphUtils.TryAcceptAll(EmporiumEntry.Instance.afterhourInventory, item);
		_haul.Add(item);
		Debug.Log("[ProbablyThief] 铤而走险追加掉落：" + item.identifier + "，剩余 " + remaining);
	}
}
