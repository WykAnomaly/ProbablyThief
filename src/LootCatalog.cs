using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DeepSpaceFriendBook;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ProbablyThief;

internal sealed class LootItemDef
{
	internal string Id;
	internal float Weight;
}

internal sealed class LootTableDef
{
	internal string Id;
	internal string NameKey;
	internal string NameZh;
	internal string NameEn;
	internal List<LootItemDef> Items = new List<LootItemDef>();
}

internal sealed class LootGroupLink
{
	internal string TableId;
	internal float Weight;
}

internal sealed class LootGroupDef
{
	internal string Id;
	internal List<LootGroupLink> Tables = new List<LootGroupLink>();
}

internal sealed class LootEventLink
{
	internal string EventId;
	internal float Weight;
}

internal sealed class LootLocationDef
{
	internal string Id;
	internal string Region;
	internal string GroupId;
	internal string NameKey;
	internal string NameZh;
	internal string NameEn;
	internal string DescriptionKey;
	internal string DescriptionZh;
	internal string DescriptionEn;
	internal List<LootEventLink> Events = new List<LootEventLink>();
}

internal sealed class LootEventChoice
{
	internal string Id;
	internal string LabelKey;
	internal string LabelZh;
	internal string LabelEn;
}

internal sealed class LootEventDef
{
	internal string Id;
	internal string NameKey;
	internal string NameZh;
	internal string NameEn;
	internal string DescriptionKey;
	internal string DescriptionZh;
	internal string DescriptionEn;
	internal float AlertGain;
	internal List<LootEventChoice> Choices = new List<LootEventChoice>();
}

/// <summary>
/// 零元购战利品表的纯数据层：总表 → 分表 → 物品。
/// 数据现在从 Data/*.json 读取；后续 CSV 只需转换成同样的三张表。
/// </summary>
internal static class LootCatalog
{
	internal const string Owner = "probably_thief";

	private static readonly Dictionary<string, LootGroupDef> Groups = new Dictionary<string, LootGroupDef>(StringComparer.Ordinal);
	private static readonly Dictionary<string, LootTableDef> Tables = new Dictionary<string, LootTableDef>(StringComparer.Ordinal);
	private static readonly Dictionary<string, LootLocationDef> LocationsById = new Dictionary<string, LootLocationDef>(StringComparer.Ordinal);
	private static readonly Dictionary<string, LootEventDef> EventsById = new Dictionary<string, LootEventDef>(StringComparer.Ordinal);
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
			string folder = Path.Combine(ModPaths.Folder, "Data");
			LoadTables(folder);
			LoadGroups(folder);
			LoadEvents(folder);
			LoadLocations(folder);
			if (Tables.Count == 0 || Groups.Count == 0)
			{
				InstallFallback();
			}
			Register();
			RegisterText();
			LogCounts();
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[ProbablyThief] 读取战利品表失败，改用临时测试表：" + ex.Message);
			Tables.Clear();
			Groups.Clear();
			LocationsById.Clear();
			EventsById.Clear();
			InstallFallback();
			Register();
			RegisterText();
			LogCounts();
		}
	}

	internal static List<LootLocationDef> AllLocations()
	{
		Load();
		return new List<LootLocationDef>(LocationsById.Values);
	}

	internal static LootEventDef GetEvent(string id)
	{
		Load();
		if (!string.IsNullOrEmpty(id) && EventsById.TryGetValue(id, out LootEventDef value))
		{
			return value;
		}
		return null;
	}

	internal static LootLocationDef GetLocation(string id)
	{
		Load();
		if (!string.IsNullOrEmpty(id) && LocationsById.TryGetValue(id, out LootLocationDef value))
		{
			return value;
		}
		return null;
	}

	internal static LootGroupDef GetGroup(string id)
	{
		Load();
		if (!string.IsNullOrEmpty(id) && Groups.TryGetValue(id, out LootGroupDef value))
		{
			return value;
		}
		return null;
	}

	internal sealed class LootLine
	{
		internal string TableId;
		internal string TableName;
		internal float Percent;
		internal string Richness;
		internal string Color;
	}

	internal static List<LootLine> GetLootLines(string locationId)
	{
		List<LootLine> lines = new List<LootLine>();
		LootLocationDef location = GetLocation(locationId);
		if (location == null)
		{
			return lines;
		}
		LootGroupDef group = GetGroup(location.GroupId);
		if (group == null || group.Tables.Count == 0)
		{
			return lines;
		}
		float total = 0f;
		foreach (LootGroupLink link in group.Tables)
		{
			total += Math.Max(0f, link.Weight);
		}
		if (total <= 0f)
		{
			return lines;
		}
		List<LootGroupLink> sorted = new List<LootGroupLink>(group.Tables);
		sorted.Sort((a, b) => b.Weight.CompareTo(a.Weight));
		foreach (LootGroupLink link in sorted)
		{
			if (!Tables.TryGetValue(link.TableId, out LootTableDef table) || table == null)
			{
				continue;
			}
			float percent = link.Weight / total * 100f;
			string name = Loc.Get(table.NameKey);
			if (string.IsNullOrEmpty(name))
			{
				name = table.Id;
			}
			lines.Add(new LootLine
			{
				TableId = table.Id,
				TableName = name,
				Percent = percent,
				Richness = RichnessLabel(percent),
				Color = RichnessColor(percent)
			});
		}
		return lines;
	}

	internal static string BuildLocationDescription(string locationId, bool richText = true)
	{
		LootLocationDef location = GetLocation(locationId);
		if (location == null)
		{
			return "";
		}
		StringBuilder builder = new StringBuilder();
		string description = Loc.Get(location.DescriptionKey);
		if (!string.IsNullOrEmpty(description))
		{
			builder.Append(description);
		}
		LootGroupDef group = GetGroup(location.GroupId);
		if (group == null || group.Tables.Count == 0)
		{
			return builder.ToString();
		}
		float total = 0f;
		foreach (LootGroupLink link in group.Tables)
		{
			total += Math.Max(0f, link.Weight);
		}
		if (total <= 0f)
		{
			return builder.ToString();
		}
		List<LootGroupLink> sorted = new List<LootGroupLink>(group.Tables);
		sorted.Sort((a, b) => b.Weight.CompareTo(a.Weight));
		string header = Loc.Get("probably_thief.loot.available");
		if (!string.IsNullOrEmpty(header))
		{
			builder.Append(builder.Length > 0 ? "\n\n" : "").Append(header);
		}
		string format = Loc.Get("probably_thief.loot.entry");
		if (string.IsNullOrEmpty(format))
		{
			return builder.ToString();
		}
		foreach (LootGroupLink link in sorted)
		{
			LootTableDef table;
			if (!Tables.TryGetValue(link.TableId, out table) || table == null)
			{
				continue;
			}
			float ratio = link.Weight / total * 100f;
			string richness = RichnessLabel(ratio);
			string tableName = Loc.Get(table.NameKey);
			if (string.IsNullOrEmpty(tableName))
			{
				tableName = table.Id;
			}
			string line = string.Format(format, tableName, richness);
			if (richText)
			{
				line = "<color=" + RichnessColor(ratio) + ">" + line + "</color>";
			}
			builder.Append('\n').Append(line);
		}
		return builder.ToString();
	}

	internal static string RichnessLabel(float percent)
	{
		if (percent > 50f)
		{
			return Loc.Get("probably_thief.richness.abundant");
		}
		if (percent > 30f)
		{
			return Loc.Get("probably_thief.richness.plentiful");
		}
		if (percent > 10f)
		{
			return Loc.Get("probably_thief.richness.rare");
		}
		return Loc.Get("probably_thief.richness.extremely_rare");
	}

	internal static string RichnessColor(float percent)
	{
		if (percent > 50f)
		{
			return "#4CAF50";
		}
		if (percent > 30f)
		{
			return "#4A90D9";
		}
		if (percent > 10f)
		{
			return "#E6C34A";
		}
		return "#D9534F";
	}

	internal static string RollTableId(string groupId)
	{
		return LootRegistry.RollGroup(groupId);
	}

	internal static GameItem RollItem(string groupId)
	{
		string tableId = RollTableId(groupId);
		if (string.IsNullOrEmpty(tableId))
		{
			return null;
		}
		return ItemSpawner.Spawn(tableId);
	}

	private static void LoadTables(string folder)
	{
		JArray array = LoadArray(folder, new string[] { "LootTables.json", "分表.json" }, new string[] { "tables", "分表" });
		if (array == null)
		{
			return;
		}
		foreach (JToken token in array)
		{
			if (!(token is JObject obj))
			{
				continue;
			}
			LootTableDef table = new LootTableDef
			{
				Id = Text(obj, "id", "ID"),
				NameKey = Text(obj, "nameKey", "name_key"),
				NameZh = Localized(obj, "displayName", "显示名", "name"),
				NameEn = LocalizedEn(obj, "displayName", "显示名", "name"),
				Items = ReadItems(obj)
			};
			if (string.IsNullOrEmpty(table.NameKey))
			{
				table.NameKey = TextId("table", table.Id);
			}
			if (string.IsNullOrEmpty(table.NameEn))
			{
				table.NameEn = table.NameZh;
			}
			if (string.IsNullOrEmpty(table.Id) || table.Items.Count == 0 || Tables.ContainsKey(table.Id))
			{
				continue;
			}
			Tables[table.Id] = table;
		}
	}

	private static List<LootItemDef> ReadItems(JObject obj)
	{
		List<LootItemDef> list = new List<LootItemDef>();
		JArray array = ArrayField(obj, "items", "物品", "loot");
		if (array == null)
		{
			return list;
		}
		foreach (JToken token in array)
		{
			if (!(token is JObject item))
			{
				continue;
			}
			string id = Text(item, "id", "itemId", "物品id");
			float weight = Float(item, 1f, "weight", "权重");
			if (!string.IsNullOrEmpty(id) && weight > 0f)
			{
				list.Add(new LootItemDef { Id = id, Weight = weight });
			}
		}
		return list;
	}

	private static void LoadGroups(string folder)
	{
		JArray array = LoadArray(folder, new string[] { "LootGroups.json", "总表.json" }, new string[] { "groups", "总表" });
		if (array == null)
		{
			return;
		}
		foreach (JToken token in array)
		{
			if (!(token is JObject obj))
			{
				continue;
			}
			LootGroupDef group = new LootGroupDef
			{
				Id = Text(obj, "id", "ID"),
				Tables = ReadGroupTables(obj)
			};
			if (string.IsNullOrEmpty(group.Id) || group.Tables.Count == 0 || Groups.ContainsKey(group.Id))
			{
				continue;
			}
			Groups[group.Id] = group;
		}
	}

	private static List<LootGroupLink> ReadGroupTables(JObject obj)
	{
		List<LootGroupLink> list = new List<LootGroupLink>();
		JArray array = ArrayField(obj, "tables", "总表", "lootTables");
		if (array == null)
		{
			return list;
		}
		foreach (JToken token in array)
		{
			if (token is JObject item)
			{
				string id = Text(item, "id", "table", "lootTable", "战利品表");
				float weight = Float(item, 1f, "weight", "权重");
				if (!string.IsNullOrEmpty(id) && weight > 0f)
				{
					list.Add(new LootGroupLink { TableId = id, Weight = weight });
				}
			}
			else if (token.Type == JTokenType.String)
			{
				string id = token.Value<string>();
				if (!string.IsNullOrEmpty(id))
				{
					list.Add(new LootGroupLink { TableId = id, Weight = 1f });
				}
			}
		}
		return list;
	}

	private static void LoadEvents(string folder)
	{
		JArray array = LoadArray(folder, new string[] { "Events.json", "Event.json", "事件.json" }, new string[] { "events", "Event", "事件" });
		if (array == null)
		{
			return;
		}
		foreach (JToken token in array)
		{
			if (!(token is JObject obj))
			{
				continue;
			}
			string id = Text(obj, "id", "ID");
			if (string.IsNullOrEmpty(id))
			{
				continue;
			}
			LootEventDef def = new LootEventDef
			{
				Id = id,
				NameKey = Text(obj, "nameKey", "name_key"),
				NameZh = Localized(obj, "displayName", "显示名", "name"),
				NameEn = LocalizedEn(obj, "displayName", "显示名", "name"),
				DescriptionKey = Text(obj, "descriptionKey", "description_key"),
				DescriptionZh = Localized(obj, "description", "描述"),
				DescriptionEn = LocalizedEn(obj, "description", "描述"),
				AlertGain = Float(obj, 0f, "alert", "警戒"),
				Choices = ReadChoices(obj)
			};
			if (string.IsNullOrEmpty(def.NameKey))
			{
				def.NameKey = TextId("event", id);
			}
			EventsById[id] = def;
		}
	}

	private static void LoadLocations(string folder)
	{
		JArray array = LoadArray(folder, new string[] { "Locations.json", "地点.json" }, new string[] { "locations", "地点" });
		if (array == null)
		{
			return;
		}
		foreach (JToken token in array)
		{
			if (!(token is JObject obj))
			{
				continue;
			}
			LootLocationDef def = new LootLocationDef
			{
				Id = Text(obj, "id", "ID"),
				Region = Text(obj, "region", "地区"),
				GroupId = Text(obj, "lootGroupId", "lootTableId", "tableId", "战利品表id", "总表id"),
				NameKey = Text(obj, "nameKey", "name_key"),
				NameZh = Localized(obj, "displayName", "显示名", "name"),
				NameEn = LocalizedEn(obj, "displayName", "显示名", "name"),
				DescriptionKey = Text(obj, "descriptionKey", "description_key"),
				DescriptionZh = Localized(obj, "description", "描述"),
				DescriptionEn = LocalizedEn(obj, "description", "描述"),
				Events = ReadEvents(obj)
			};
			if (string.IsNullOrEmpty(def.NameKey))
			{
				def.NameKey = TextId("location", def.Id);
			}
			if (string.IsNullOrEmpty(def.DescriptionKey))
			{
				def.DescriptionKey = def.NameKey + ".desc";
			}
			if (!string.IsNullOrEmpty(def.Id))
			{
				LocationsById[def.Id] = def;
			}
		}
	}

	private static List<LootEventChoice> ReadChoices(JObject obj)
	{
		List<LootEventChoice> list = new List<LootEventChoice>();
		JArray array = ArrayField(obj, "choices", "选项");
		if (array == null)
		{
			return list;
		}
		foreach (JToken token in array)
		{
			if (!(token is JObject choice))
			{
				continue;
			}
			string id = Text(choice, "id", "ID");
			if (string.IsNullOrEmpty(id))
			{
				continue;
			}
			list.Add(new LootEventChoice
			{
				Id = id,
				LabelKey = Text(choice, "labelKey", "label_key"),
				LabelZh = Localized(choice, "label", "显示名"),
				LabelEn = LocalizedEn(choice, "label", "显示名")
			});
		}
		return list;
	}

	private static List<LootEventLink> ReadEvents(JObject obj)
	{
		List<LootEventLink> list = new List<LootEventLink>();
		JArray array = ArrayField(obj, "events", "事件");
		if (array == null)
		{
			return list;
		}
		foreach (JToken token in array)
		{
			if (!(token is JObject item))
			{
				continue;
			}
			string id = Text(item, "id", "eventId", "事件id");
			float weight = Float(item, 1f, "weight", "权重");
			if (!string.IsNullOrEmpty(id) && weight > 0f)
			{
				list.Add(new LootEventLink { EventId = id, Weight = weight });
			}
		}
		return list;
	}

	private static JArray LoadArray(string folder, string[] fileNames, string[] keys)
	{
		if (string.IsNullOrEmpty(folder) || !System.IO.Directory.Exists(folder))
		{
			return null;
		}
		foreach (string fileName in fileNames)
		{
			string path = Path.Combine(folder, fileName);
			if (!File.Exists(path))
			{
				continue;
			}
			JToken root = JToken.Parse(File.ReadAllText(path));
			if (root is JArray direct)
			{
				return direct;
			}
			if (root is JObject obj)
			{
				// 兼容“单个对象就是一张表/一个总表/一个地点”的手写格式。
				if (obj["id"] != null)
				{
					return new JArray(obj);
				}
				foreach (string key in keys)
				{
					JArray array = obj[key] as JArray;
					if (array != null)
					{
						return array;
					}
				}
			}
		}
		return null;
	}

	private static void InstallFallback()
	{
		Tables["test_junk"] = new LootTableDef
		{
			Id = "test_junk",
			NameKey = "probably_thief.table.test_junk.name",
			NameZh = "测试垃圾",
			NameEn = "Test Junk",
			Items = new List<LootItemDef> { new LootItemDef { Id = "junk", Weight = 1f } }
		};
		Groups["test_mall"] = new LootGroupDef
		{
			Id = "test_mall",
			Tables = new List<LootGroupLink> { new LootGroupLink { TableId = "test_junk", Weight = 1f } }
		};
		LocationsById["test_mall"] = new LootLocationDef
		{
			Id = "test_mall",
			Region = "LOWER_LEVEL",
			GroupId = "test_mall",
			NameKey = "probably_thief.location.test_mall.name",
			NameZh = "测试商场",
			NameEn = "Test Mall",
			DescriptionKey = "probably_thief.location.test_mall.desc",
			DescriptionZh = "临时测试地点。",
			DescriptionEn = "Temporary test location."
		};
		EventsById["test_none"] = new LootEventDef
		{
			Id = "test_none",
			NameKey = "probably_thief.event.test_none.name",
			NameZh = "无事件",
			NameEn = "No Event"
		};
	}

	private static void Register()
	{
		foreach (LootTableDef table in Tables.Values)
		{
			(string, float)[] entries = new (string, float)[table.Items.Count];
			for (int i = 0; i < table.Items.Count; i++)
			{
				entries[i] = (table.Items[i].Id, table.Items[i].Weight);
			}
			LootRegistry.RegisterTable(Owner, table.Id, entries);
		}
		foreach (LootGroupDef group in Groups.Values)
		{
			(string, float)[] entries = new (string, float)[group.Tables.Count];
			for (int i = 0; i < group.Tables.Count; i++)
			{
				entries[i] = (group.Tables[i].TableId, group.Tables[i].Weight);
			}
			LootRegistry.RegisterGroup(Owner, group.Id, entries);
		}
	}

	private static void RegisterText()
	{
		// 新的数据格式只保存 nameKey/descriptionKey，文本由 Localization/Loot.json 提供。
		// 这里仅兼容旧的内联 displayName/description。
		foreach (LootTableDef table in Tables.Values)
		{
			if (!string.IsNullOrEmpty(table.NameZh) || !string.IsNullOrEmpty(table.NameEn))
			{
				Loc.RegisterText(table.NameKey, table.NameZh, table.NameEn);
			}
		}
		foreach (LootLocationDef location in LocationsById.Values)
		{
			if (!string.IsNullOrEmpty(location.NameZh) || !string.IsNullOrEmpty(location.NameEn))
			{
				Loc.RegisterText(location.NameKey, location.NameZh, location.NameEn);
			}
			if (!string.IsNullOrEmpty(location.DescriptionZh) || !string.IsNullOrEmpty(location.DescriptionEn))
			{
				Loc.RegisterText(location.DescriptionKey, location.DescriptionZh, location.DescriptionEn);
			}
		}
		foreach (LootEventDef ev in EventsById.Values)
		{
			if (!string.IsNullOrEmpty(ev.NameZh) || !string.IsNullOrEmpty(ev.NameEn))
			{
				Loc.RegisterText(ev.NameKey, ev.NameZh, ev.NameEn);
			}
		}
	}

	internal static string TextId(string kind, string id)
	{
		return "probably_thief." + kind + "." + id;
	}

	private static void LogCounts()
	{
		Debug.Log("[ProbablyThief] 战利品表已加载：" + Groups.Count + " 总表 / " + Tables.Count + " 分表 / " + LocationsById.Count + " 地点 / " + EventsById.Count + " 事件。");
		foreach (LootEventDef ev in EventsById.Values)
		{
			string eventName = Loc.Get(ev.NameKey);
			if (string.IsNullOrEmpty(eventName))
			{
				Debug.Log("[ProbablyThief] 空事件名称可解析：" + ev.Id + "（权重测试）");
			}
		}
		if (Groups.ContainsKey("test_mall"))
		{
			string test = LootRegistry.RollGroup("test_mall");
			Debug.Log("[ProbablyThief] 临时战利品表测试：" + (string.IsNullOrEmpty(test) ? "<empty>" : test));
		}
		foreach (LootLocationDef location in LocationsById.Values)
		{
			Debug.Log("[ProbablyThief] 地点描述测试 " + location.Id + "：\n" + BuildLocationDescription(location.Id));
		}
	}

	private static string Text(JObject obj, params string[] names)
	{
		JToken token = Field(obj, names);
		return token != null ? (token.Value<string>() ?? "") : "";
	}

	private static float Float(JObject obj, float fallback, params string[] names)
	{
		JToken token = Field(obj, names);
		if (token == null)
		{
			return fallback;
		}
		float value;
		return float.TryParse(token.ToString(), out value) && value > 0f ? value : fallback;
	}

	private static string Localized(JObject obj, params string[] names)
	{
		JToken token = Field(obj, names);
		if (token == null)
		{
			return "";
		}
		if (token is JObject loc)
		{
			return loc.Value<string>("zh") ?? loc.Value<string>("cn") ?? loc.Value<string>("en") ?? "";
		}
		if (token is JArray array && array.Count > 0)
		{
			return array[0] is JObject first ? (first.Value<string>("zh") ?? first.Value<string>("en") ?? "") : (array[0].Value<string>() ?? "");
		}
		return token.Value<string>() ?? "";
	}

	private static string LocalizedEn(JObject obj, params string[] names)
	{
		JToken token = Field(obj, names);
		if (token == null)
		{
			return "";
		}
		if (token is JObject loc)
		{
			return loc.Value<string>("en") ?? loc.Value<string>("zh") ?? "";
		}
		if (token is JArray array && array.Count > 0)
		{
			return array[0] is JObject first ? (first.Value<string>("en") ?? first.Value<string>("zh") ?? "") : (array[0].Value<string>() ?? "");
		}
		return token.Value<string>() ?? "";
	}

	private static JToken Field(JObject obj, params string[] names)
	{
		foreach (string name in names)
		{
			JToken token = obj[name];
			if (token != null)
			{
				return token;
			}
		}
		return null;
	}

	private static JArray ArrayField(JObject obj, params string[] names)
	{
		return Field(obj, names) as JArray;
	}
}
