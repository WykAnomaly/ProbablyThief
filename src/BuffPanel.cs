using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DeepSpaceFriendBook;
using UnityEngine;
using UnityEngine.UI;

namespace ProbablyThief;

/// <summary>
/// 进入地点后显示实际随行熟客的当前增益。主 mod 只提供特质数据/经验，
/// 这里只读取快照，不改特质或邀请状态。
/// </summary>
internal static class BuffPanel
{
	private sealed class BuffEntry
	{
		internal NightTraitView Trait;
		internal int PerfumeInfluence;
		internal string Source;
	}

	private static bool _installed;
	private static CustomUIWindow _window;
	private static CustomUIWindow _detail;
	private static string _locationId;
	private static List<ProfileView> _profiles;

	internal static void Install()
	{
		if (_installed)
		{
			return;
		}
		_installed = true;
		DSFBApi.NightOutingArrivedAll += OnArrivedAll;
		DSFBApi.OutingPerfumeChanged += OnPerfumeChanged;
		ModHook.OnAfterhourLeaveEarly += OnLeft;
	}

	private static void OnLeft(string locationId)
	{
		if (_detail != null && _detail.IsAlive)
		{
			_detail.Close();
		}
		_detail = null;
		if (_window != null && _window.IsAlive)
		{
			_window.Close();
		}
		_window = null;
		_locationId = null;
		_profiles = null;
	}

	private static void OnPerfumeChanged()
	{
		try
		{
			if (_window == null || !_window.IsAlive || _profiles == null || string.IsNullOrEmpty(_locationId))
			{
				return;
			}
			if (_detail != null && _detail.IsAlive)
			{
				_detail.Close();
			}
			_detail = null;
			List<BuffEntry> entries = Collect(_locationId, _profiles);
			Show(_locationId, _profiles, entries);
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] 刷新香水增益失败：" + ex.Message);
		}
	}

	private static void OnArrivedAll(string locationId, List<ProfileView> profiles)
	{
		try
		{
			if (profiles == null || profiles.Count == 0)
			{
				return;
			}
			_locationId = locationId;
			_profiles = new List<ProfileView>(profiles);
			List<BuffEntry> entries = Collect(locationId, _profiles);
			Debug.Log("[ProbablyThief] 随行熟客：" + _profiles.Count + " 人，当前增益：" + entries.Count + " 项");
			Show(locationId, _profiles, entries);
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] 显示当前增益失败：" + ex.Message);
		}
	}

	private static List<BuffEntry> Collect(string locationId, List<ProfileView> profiles)
	{
		List<BuffEntry> list = new List<BuffEntry>();
		OutingPerfumeView perfume = DSFBApi.GetActiveOutingPerfume();
		if (perfume != null && perfume.Influence != 0)
		{
			list.Add(new BuffEntry { PerfumeInfluence = perfume.Influence });
		}
		Dictionary<string, BuffEntry> byId = new Dictionary<string, BuffEntry>(StringComparer.Ordinal);
		foreach (ProfileView profile in profiles)
		{
			if (profile == null)
			{
				continue;
			}
			foreach (NightTraitView trait in profile.NightTraits)
			{
				if (trait == null || !CompanionState.Applies(trait, locationId))
				{
					continue;
				}
				BuffEntry existing;
				if (byId.TryGetValue(trait.Id, out existing))
				{
					if (existing.Trait.Level >= trait.Level)
					{
						continue;
					}
					list.Remove(existing);
				}
				BuffEntry entry = new BuffEntry { Trait = trait, Source = profile.DisplayName };
				byId[trait.Id] = entry;
				list.Add(entry);
			}
		}
		return list;
	}

	private static void Show(string locationId, List<ProfileView> profiles, List<BuffEntry> entries)
	{
		if (CustomUIManager.Instance == null)
		{
			return;
		}
		if (_window != null && _window.IsAlive)
		{
			_window.Close();
		}
		CustomUIBuilder builder = CustomUIManager.Instance.CreateWindow("probably_thief_buffs", Loc.Get("probably_thief.ui.buffs_title"), "meta", null, CustomUIManager.Style.Game);
		builder.SetSize(520f, 460f).SetPosition(new Vector2(0f, 80f)).SetCloseOnEscape(false).SetDraggable(true);
		if (builder.Handle.frame != null && builder.Handle.frame.closeButton != null)
		{
			builder.Handle.frame.closeButton.gameObject.SetActive(false);
		}
		builder.AddLabel(Loc.Get("probably_thief.ui.party_header"));
		foreach (ProfileView profile in profiles)
		{
			if (profile != null)
			{
				builder.AddLabel(profile.DisplayName);
			}
		}
		if (entries.Count == 0)
		{
			builder.AddLabel(Loc.Get("probably_thief.ui.party_no_buffs"));
		}
		foreach (BuffEntry entry in entries)
		{
			builder.AddLabel(EntryTitle(entry));
			BuffEntry captured = entry;
			builder.AddButton(Loc.Get("probably_thief.ui.buff_detail"), delegate
			{
				ShowDetail(captured);
			});
			builder.AddLabel(string.Format(Loc.Get("probably_thief.ui.buff_source"), EntrySource(entry)));
		}
		ConfirmationSkin.Apply(builder.Handle);
		_window = builder.Show();
		FitWindowHeight(_window);
	}

	private static void FitWindowHeight(CustomUIWindow window)
	{
		if (window == null || window.Rect == null)
		{
			return;
		}
		float height = window.Rect.rect.height;
		LayoutRebuilder.ForceRebuildLayoutImmediate(window.Rect);
		float target = Mathf.Ceil(LayoutUtility.GetPreferredHeight(window.Rect));
		if (target <= 0f || float.IsNaN(target) || float.IsInfinity(target) || Mathf.Abs(target - height) < 0.5f)
		{
			return;
		}
		float width = window.Rect.rect.width;
		if (width <= 0f || float.IsNaN(width) || float.IsInfinity(width))
		{
			width = 520f;
		}
		Debug.Log("[ProbablyThief] 增益窗口高度自适应：" + height + " -> " + target);
		window.SetSize(width, target);
		Vector2 position = window.Rect.anchoredPosition;
		position.y += (1f - window.Rect.pivot.y) * (height - target);
		window.Rect.anchoredPosition = position;
	}

	private static string FormatDescription(string description, int level)
	{
		string text = (description ?? "").Replace("{Lv}", Math.Max(1, level).ToString(CultureInfo.InvariantCulture));
		return EvaluateNumericExpressions(text);
	}

	private static string EvaluateNumericExpressions(string text)
	{
		StringBuilder builder = new StringBuilder(text.Length);
		int index = 0;
		while (index < text.Length)
		{
			if (!IsExpressionStart(text, index))
			{
				builder.Append(text[index]);
				index++;
				continue;
			}
			int end = index;
			while (end < text.Length && IsExpressionChar(text[end]))
			{
				end++;
			}
			string raw = text.Substring(index, end - index);
			string expression = raw.TrimEnd();
			double value;
			if (expression.Length > 0 && HasOperator(expression) && TryEvaluate(expression, out value))
			{
				if (expression[0] == '+' && value >= 0.0)
				{
					builder.Append('+');
				}
				builder.Append(value.ToString("0.##", CultureInfo.InvariantCulture));
				builder.Append(raw.Substring(expression.Length));
				index = end;
				continue;
			}
			builder.Append(text[index]);
			index++;
		}
		return builder.ToString();
	}

	private static bool IsExpressionStart(string text, int index)
	{
		char c = text[index];
		if (index > 0 && char.IsLetterOrDigit(text[index - 1]))
		{
			return false;
		}
		if (c == ')' || char.IsDigit(c) || c == '.' || c == '(')
		{
			return true;
		}
		if ((c == '+' || c == '-') && index + 1 < text.Length)
		{
			char next = text[index + 1];
			return char.IsDigit(next) || next == '(' || next == '.';
		}
		return false;
	}

	private static bool IsExpressionChar(char c)
	{
		return char.IsDigit(c) || c == '.' || c == '+' || c == '-' || c == '*' || c == '/' || c == '(' || c == ')' || char.IsWhiteSpace(c);
	}

	private static bool HasOperator(string expression)
	{
		for (int i = 1; i < expression.Length; i++)
		{
			char c = expression[i];
			if (c == '*' || c == '/' || c == '+' || c == '-')
			{
				return true;
			}
		}
		return false;
	}

	private static bool TryEvaluate(string expression, out double value)
	{
		value = 0.0;
		int index = 0;
		if (!ParseAddSubtract(expression, ref index, out value))
		{
			return false;
		}
		SkipSpaces(expression, ref index);
		return index == expression.Length && !double.IsNaN(value) && !double.IsInfinity(value);
	}

	private static bool ParseAddSubtract(string expression, ref int index, out double value)
	{
		if (!ParseMultiplyDivide(expression, ref index, out value))
		{
			return false;
		}
		while (true)
		{
			SkipSpaces(expression, ref index);
			if (index >= expression.Length || (expression[index] != '+' && expression[index] != '-'))
			{
				return true;
			}
			char operation = expression[index++];
			double right;
			if (!ParseMultiplyDivide(expression, ref index, out right))
			{
				return false;
			}
			value = operation == '+' ? value + right : value - right;
		}
	}

	private static bool ParseMultiplyDivide(string expression, ref int index, out double value)
	{
		if (!ParseUnary(expression, ref index, out value))
		{
			return false;
		}
		while (true)
		{
			SkipSpaces(expression, ref index);
			if (index >= expression.Length || (expression[index] != '*' && expression[index] != '/'))
			{
				return true;
			}
			char operation = expression[index++];
			double right;
			if (!ParseUnary(expression, ref index, out right))
			{
				return false;
			}
			if (operation == '*')
			{
				value *= right;
			}
			else
			{
				if (Math.Abs(right) < 0.0000001)
				{
					return false;
				}
				value /= right;
			}
		}
	}

	private static bool ParseUnary(string expression, ref int index, out double value)
	{
		SkipSpaces(expression, ref index);
		bool negative = false;
		if (index < expression.Length && (expression[index] == '+' || expression[index] == '-'))
		{
			negative = expression[index] == '-';
			index++;
		}
		if (!ParsePrimary(expression, ref index, out value))
		{
			return false;
		}
		if (negative)
		{
			value = 0.0 - value;
		}
		return true;
	}

	private static bool ParsePrimary(string expression, ref int index, out double value)
	{
		value = 0.0;
		SkipSpaces(expression, ref index);
		if (index >= expression.Length)
		{
			return false;
		}
		if (expression[index] == '(')
		{
			index++;
			if (!ParseAddSubtract(expression, ref index, out value))
			{
				return false;
			}
			SkipSpaces(expression, ref index);
			if (index >= expression.Length || expression[index] != ')')
			{
				return false;
			}
			index++;
			return true;
		}
		int start = index;
		bool dot = false;
		while (index < expression.Length)
		{
			char c = expression[index];
			if (char.IsDigit(c))
			{
				index++;
				continue;
			}
			if (c == '.' && !dot)
			{
				dot = true;
				index++;
				continue;
			}
			break;
		}
		if (index == start)
		{
			return false;
		}
		return double.TryParse(expression.Substring(start, index - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
	}

	private static void SkipSpaces(string expression, ref int index)
	{
		while (index < expression.Length && char.IsWhiteSpace(expression[index]))
		{
			index++;
		}
	}

	private static string EntryTitle(BuffEntry entry)
	{
		if (entry == null)
		{
			return "";
		}
		if (entry.PerfumeInfluence != 0)
		{
			return string.Format(Loc.Get("probably_thief.ui.perfume_title"), PerfumeName(entry.PerfumeInfluence));
		}
		return string.Format(Loc.Get("probably_thief.ui.buff_title"), entry.Trait.Name, entry.Trait.Level);
	}

	private static string EntrySource(BuffEntry entry)
	{
		if (entry == null)
		{
			return "";
		}
		if (entry.PerfumeInfluence != 0)
		{
			return Loc.Get("probably_thief.ui.perfume_source_name");
		}
		return entry.Source ?? "";
	}

	private static string PerfumeName(int influence)
	{
		return influence == 2 ? Loc.Get("probably_thief.ui.perfume.pheromone") : Loc.Get("probably_thief.ui.perfume.neuroactive");
	}

	private static string PerfumeDescription(int influence)
	{
		return influence == 2 ? Loc.Get("probably_thief.ui.perfume.pheromone.desc") : Loc.Get("probably_thief.ui.perfume.neuroactive.desc");
	}

	private static void ShowDetail(BuffEntry entry)
	{
		if (entry == null || CustomUIManager.Instance == null)
		{
			return;
		}
		string title = EntryTitle(entry);
		string description = entry.PerfumeInfluence != 0 ? PerfumeDescription(entry.PerfumeInfluence) : FormatDescription(entry.Trait.Description, entry.Trait.Level);
		if (_detail != null && _detail.IsAlive)
		{
			_detail.Close();
		}
		CustomUIBuilder builder = CustomUIManager.Instance.CreateWindow("probably_thief_buff_detail", title, "meta", null, CustomUIManager.Style.Game);
		builder.SetCloseOnEscape(true);
		builder.AddHeader(title);
		builder.AddLabel(description);
		builder.AddLabel(string.Format(Loc.Get("probably_thief.ui.buff_source"), EntrySource(entry)));
		builder.AddButton(Loc.Get("probably_thief.ui.close"), delegate
		{
			builder.Handle.Close();
		});
		builder.SetSize(460f, 360f);
		ConfirmationSkin.Apply(builder.Handle);
		_detail = builder.Show();
	}
}
