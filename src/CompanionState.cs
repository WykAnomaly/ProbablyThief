using System;
using System.Collections.Generic;
using DeepSpaceFriendBook;
using UnityEngine;

namespace ProbablyThief;

/// <summary>
/// 主模组负责邀请和到达/返回事件；这里缓存当前地点实际随行的熟客，
/// 供拾荒计算使用，并在回店时按主模组约定增加特质经验。
/// </summary>
internal static class CompanionState
{
	private static readonly Dictionary<string, List<ProfileView>> Pools = new Dictionary<string, List<ProfileView>>(StringComparer.Ordinal);
	private static bool _installed;

	internal static void Install()
	{
		if (_installed)
		{
			return;
		}
		_installed = true;
		DSFBApi.NightOutingArrived += OnArrived;
		DSFBApi.NightOutingCompleted += OnCompleted;
		DSFBApi.NightOutingMissed += OnMissed;
		ModHook.OnGameLoadedLate += ClearAll;
		ModHook.OnNewGameStarted += OnNewGameStarted;
	}

	private static void ClearAll()
	{
		Pools.Clear();
	}

	private static void OnNewGameStarted(string scenarioId)
	{
		Pools.Clear();
	}

	internal static int LevelAt(string locationId, string traitId)
	{
		if (string.IsNullOrEmpty(locationId) || string.IsNullOrEmpty(traitId))
		{
			return 0;
		}
		int level = 0;
		foreach (ProfileView profile in At(locationId))
		{
			foreach (NightTraitView trait in profile.NightTraits)
			{
				if (trait == null || trait.Id != traitId)
				{
					continue;
				}
				if (!Applies(trait, locationId))
				{
					continue;
				}
				if (trait.Level > level)
				{
					level = trait.Level;
				}
			}
		}
		return level;
	}

	internal static bool Has(string locationId, string traitId)
	{
		return LevelAt(locationId, traitId) > 0;
	}

	internal static List<ProfileView> At(string locationId)
	{
		if (!string.IsNullOrEmpty(locationId) && Pools.TryGetValue(locationId, out List<ProfileView> list))
		{
			return list;
		}
		return new List<ProfileView>();
	}

	private static void OnArrived(ProfileView profile, NightLocationView location)
	{
		if (profile == null || location == null || string.IsNullOrEmpty(location.Id))
		{
			return;
		}
		if (!Pools.TryGetValue(location.Id, out List<ProfileView> list))
		{
			list = new List<ProfileView>();
			Pools[location.Id] = list;
		}
		foreach (ProfileView existing in list)
		{
			if (existing != null && existing.Id == profile.Id)
			{
				return;
			}
		}
		list.Add(profile);
	}

	private static void OnCompleted(NightOutingResult result)
	{
		if (result == null || string.IsNullOrEmpty(result.LocationId))
		{
			return;
		}
		foreach (ProfileView profile in result.Profiles)
		{
			if (profile == null)
			{
				continue;
			}
			foreach (NightTraitView trait in profile.NightTraits)
			{
				if (trait != null && Applies(trait, result.LocationId))
				{
					DSFBApi.TryAddNightTraitExperience(profile.Id, trait.Source, 1);
				}
			}
		}
		Pools.Remove(result.LocationId);
	}

	private static void OnMissed(ProfileView profile, string locationId)
	{
		// 爽约不获得经验，也不保留随行缓存。
		if (!string.IsNullOrEmpty(locationId) && Pools.TryGetValue(locationId, out List<ProfileView> list))
		{
			list.RemoveAll(item => item == null || (profile != null && item.Id == profile.Id));
			if (list.Count == 0)
			{
				Pools.Remove(locationId);
			}
		}
	}

	internal static bool Applies(NightTraitView trait, string locationId)
	{
		if (trait == null || trait.Locations == null)
		{
			return false;
		}
		for (int i = 0; i < trait.Locations.Length; i++)
		{
			if (string.Equals(trait.Locations[i], locationId, StringComparison.Ordinal))
			{
				return true;
			}
		}
		return false;
	}
}
