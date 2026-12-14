using UnityEngine;
using DeepSpaceFriendBook;

namespace ProbablyThief;

public static class ProbablyThiefApi
{
	public static GameItem RollLoot(string locationId)
	{
		LootLocationDef location = LootCatalog.GetLocation(locationId);
		return location == null ? null : LootCatalog.RollItem(location.GroupId);
	}

	public static string GetLocationDescription(string locationId)
	{
		return LootCatalog.BuildLocationDescription(locationId);
	}

	public static string RollTableId(string groupId)
	{
		return LootCatalog.RollTableId(groupId);
	}
}
