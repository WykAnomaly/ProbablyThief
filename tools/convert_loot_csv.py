import csv
import io
import json
import os
import re

import openpyxl

SOURCE = r"C:\Users\Wyk\Downloads\mod\战利品表"
ROOT = r"C:\Users\Wyk\Downloads\mod\work\ProbablyThief"
OUT = os.path.join(ROOT, "Data")
LOCALIZATION = os.path.join(ROOT, "Localization", "Loot.json")

TABLE_META = {
    "药品": ("medical", "Medical", "药品"),
    "食物": ("food", "Food", "食物"),
    "材料": ("material", "Materials", "材料"),
    "奢侈品": ("luxury", "Luxury Goods", "奢侈品"),
    "工具": ("tool", "Tools", "工具"),
    "武器、军需品": ("weapon", "Weapons & Munitions", "武器、军需品"),
    "钥匙卡": ("keycard", "Keycards", "钥匙卡"),
    "医疗物资箱": ("medical_crate", "Medical Supply Crate", "医疗物资箱"),
    "工程铸造厂物资箱": ("engineering_crate", "Engineering Foundry Crate", "工程铸造厂物资箱"),
    "治安部物资箱": ("security_crate", "Security Supply Crate", "治安部物资箱"),
    "后勤服务部物资箱": ("logistics_crate", "Logistics Service Crate", "后勤服务部物资箱"),
    "日用品": ("household", "Household Goods", "日用品"),
    "弹药": ("ammo", "Ammunition", "弹药"),
    "机器": ("machine", "Machines & Modules", "机器与模组"),
}

LOCATION_META = {
    "上层区住宅": ("upper_residence", "Upper Level Residence", "UPPER_LEVEL", "Homes of the Upper Level elites."),
    "上层区医院": ("upper_hospital", "Upper Level Hospital", "UPPER_LEVEL", "The Upper Level's main hospital. Most Lower Level residents will never see the medicine inside."),
    "配给站仓库": ("commissary_warehouse", "Commissary Warehouse", "LOWER_LEVEL", "Usually entered through the front door; using the back door is a novelty."),
    "工程部": ("engineering_department", "Engineering Department", "LOWER_LEVEL", "The material warehouse of those hard-hat folks."),
    "治安部仓库": ("security_warehouse", "Security Warehouse", "SECURITY", "Pulling teeth from a tiger's mouth."),
}

MISSING_ITEMS = {
    "医疗物资箱": [("med_box", 1)],
    "工程铸造厂物资箱": [("eng_box", 1)],
    "后勤服务部物资箱": [("service_box", 1)],
}

EVENT_ID = "test_empty"
EVENT_KEY = f"probably_thief.event.{EVENT_ID}.name"


def read_csv(path):
    raw = open(path, "rb").read()
    text = raw.decode("gb18030")
    return list(csv.reader(io.StringIO(text, newline="")))


def read_categories():
    path = os.path.join(SOURCE, "分表", "分表.csv")
    wb = openpyxl.load_workbook(io.BytesIO(open(path, "rb").read()), data_only=True)
    ws = wb.worksheets[0]
    result = []
    for row in ws.iter_rows(min_row=2, values_only=True):
        name = str(row[1]).strip() if row and row[1] else ""
        if name in TABLE_META:
            result.append(name)
    return result


def expand_item(item, weight_text):
    if item == "cassette1-7" and "均" in weight_text:
        m = re.search(r"(\d+(?:\.\d+)?)", weight_text)
        weight = float(m.group(1)) if m else 1.0
        return [(f"cassette{i}", weight) for i in range(1, 8)]
    if item == "cassette1-7l" and "均" in weight_text:
        m = re.search(r"(\d+(?:\.\d+)?)", weight_text)
        weight = float(m.group(1)) if m else 1.0
        return [(f"cassette{i}l", weight) for i in range(1, 8)]
    try:
        weight = float(weight_text)
    except ValueError:
        return []
    return [(item, weight)] if weight > 0 else []


def read_items(category):
    path = os.path.join(SOURCE, "分表", f"分表物品及权重-{category}.csv")
    items = []
    if os.path.exists(path):
        rows = read_csv(path)
        for row in rows[1:]:
            if not row or not row[0].strip():
                continue
            item = row[0].strip()
            weight_text = row[1].strip() if len(row) > 1 else ""
            items.extend(expand_item(item, weight_text))
    if not items:
        items = MISSING_ITEMS.get(category, [])
    return [{"id": item, "weight": weight} for item, weight in items]


def read_locations():
    rows = read_csv(os.path.join(SOURCE, "总表", "总池数据.csv"))
    locations = []
    for row in rows[1:]:
        if not row or len(row) < 3:
            continue
        name = row[1].strip()
        if name not in LOCATION_META:
            continue
        loc_id, en, region, desc_en = LOCATION_META[name]
        locations.append({
            "id": loc_id,
            "region": region,
            "lootGroupId": loc_id,
            "nameKey": f"probably_thief.location.{loc_id}.name",
            "descriptionKey": f"probably_thief.location.{loc_id}.desc",
            "events": [{"id": EVENT_ID, "weight": 1}],
            "_zh": name,
            "_en": en,
            "_descZh": row[4].strip() if len(row) > 4 else "",
            "_descEn": desc_en,
        })
    return locations


def preserve_existing_location_events(locations):
    """CSV 目前不含事件配置；重生成地点时保留已有地点的事件链接。"""
    path = os.path.join(OUT, "Locations.json")
    if not os.path.exists(path):
        return locations
    try:
        with open(path, encoding="utf-8") as f:
            existing = json.load(f)
    except Exception:
        return locations
    old_events = {}
    for entry in existing.get("locations", []):
        if isinstance(entry, dict) and entry.get("id"):
            old_events[entry["id"]] = entry.get("events")
    for location in locations:
        events = old_events.get(location["id"])
        if events:
            location["events"] = events
    return locations


def read_groups(locations):
    groups = []
    for location in locations:
        name = location["_zh"]
        path = os.path.join(SOURCE, "总表", f"总表-{name}.csv")
        if not os.path.exists(path):
            continue
        tables = []
        for row in read_csv(path)[1:]:
            if not row or not row[0].strip() or len(row) < 2:
                continue
            table_cn = row[0].strip()
            if table_cn not in TABLE_META:
                continue
            try:
                weight = float(row[1].strip())
            except ValueError:
                continue
            if weight > 0:
                tables.append({"id": TABLE_META[table_cn][0], "weight": weight})
        groups.append({"id": location["id"], "tables": tables})
    return groups


def main():
    categories = read_categories()
    tables = []
    entries = []

    for category in categories:
        table_id, en, zh = TABLE_META[category]
        name_key = f"probably_thief.table.{table_id}.name"
        tables.append({
            "id": table_id,
            "nameKey": name_key,
            "items": read_items(category),
        })
        entries.append({"id": name_key, "zh": zh, "en": en})

    for category, items in MISSING_ITEMS.items():
        table_id, en, zh = TABLE_META[category]
        if not any(t["id"] == table_id for t in tables):
            name_key = f"probably_thief.table.{table_id}.name"
            tables.append({
                "id": table_id,
                "nameKey": name_key,
                "items": [{"id": item, "weight": weight} for item, weight in items],
            })
            entries.append({"id": name_key, "zh": zh, "en": en})

    locations = read_locations()
    locations = preserve_existing_location_events(locations)
    groups = read_groups(locations)

    for location in locations:
        entries.append({"id": location["nameKey"], "zh": location["_zh"], "en": location["_en"]})
        entries.append({"id": location["descriptionKey"], "zh": location["_descZh"], "en": location["_descEn"]})
        location.pop("_zh", None)
        location.pop("_en", None)
        location.pop("_descZh", None)
        location.pop("_descEn", None)

    entries.append({"id": EVENT_KEY, "zh": "", "en": ""})

    entries.extend([
        {"id": "probably_thief.richness.abundant", "zh": "丰富", "en": "Abundant"},
        {"id": "probably_thief.richness.plentiful", "zh": "大量", "en": "Plentiful"},
        {"id": "probably_thief.richness.rare", "zh": "罕见", "en": "Rare"},
        {"id": "probably_thief.richness.extremely_rare", "zh": "极度罕见", "en": "Extremely Rare"},
        {"id": "probably_thief.loot.available", "zh": "可能获取到的战利品：", "en": "Possible loot:"},
        {"id": "probably_thief.loot.entry", "zh": "{0}（{1}）", "en": "{0} ({1})"},
    ])

    os.makedirs(OUT, exist_ok=True)
    events_payload = {"version": 1, "events": [{"id": EVENT_ID, "nameKey": EVENT_KEY}]}
    events_path = os.path.join(OUT, "Events.json")
    if os.path.exists(events_path):
        try:
            with open(events_path, encoding="utf-8") as f:
                events_payload = json.load(f)
        except Exception:
            pass
    payloads = [
        ("LootGroups.json", {"version": 1, "groups": groups}),
        ("LootTables.json", {"version": 1, "tables": tables}),
        ("Locations.json", {"version": 1, "locations": locations}),
        ("Events.json", events_payload),
    ]
    for name, payload in payloads:
        with open(os.path.join(OUT, name), "w", encoding="utf-8", newline="") as f:
            json.dump(payload, f, ensure_ascii=False, indent=2)
            f.write("\n")

    os.makedirs(os.path.dirname(LOCALIZATION), exist_ok=True)
    with open(LOCALIZATION, "w", encoding="utf-8", newline="") as f:
        json.dump({"version": 1, "entries": entries}, f, ensure_ascii=False, indent=2)
        f.write("\n")

    print("groups", len(groups), "tables", len(tables), "locations", len(locations), "items", sum(len(t["items"]) for t in tables))
    print("localization", len(entries))


if __name__ == "__main__":
    main()
