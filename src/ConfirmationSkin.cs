using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProbablyThief;

/// <summary>
/// 复用原版关店确认框的外观：confirmation_dialog_2x 半透明底图、
/// blue_button_2x 按钮、blue_close_button。只读取运行时 Sprite，不导出资源。
/// </summary>
internal static class ConfirmationSkin
{
	private static Sprite _background;
	private static Sprite _button;
	private static bool _lookedUp;

	internal static void Apply(CustomUIWindow window)
	{
		if (window == null || window.root == null)
		{
			return;
		}
		Lookup();
		Image background = window.root.GetComponent<Image>();
		if (background == null)
		{
			foreach (Image candidate in window.root.GetComponentsInChildren<Image>(true))
			{
				if (candidate != null && candidate.GetComponent<Button>() == null && candidate.GetComponentInParent<Button>(true) == null)
				{
					background = candidate;
					break;
				}
			}
		}
		if (background != null && _background != null)
		{
			background.sprite = _background;
			background.type = Image.Type.Sliced;
			background.color = Color.white;
		}
		Image[] images = window.root.GetComponentsInChildren<Image>(true);
		foreach (Image image in images)
		{
			if (image == null || image == background)
			{
				continue;
			}
			Button button = image.GetComponentInParent<Button>(true);
			if (button != null && _button != null)
			{
				image.sprite = _button;
				image.type = Image.Type.Sliced;
				image.color = Color.white;
			}
		}
		TextMeshProUGUI[] texts = window.root.GetComponentsInChildren<TextMeshProUGUI>(true);
		foreach (TextMeshProUGUI text in texts)
		{
			if (text == null)
			{
				continue;
			}
			Color color = text.color;
			bool inButton = text.GetComponentInParent<Button>(true) != null;
			// 按钮字统一白色；普通文字只把默认的灰/白改成白色，保留稀有度彩色。
			if (inButton || (Mathf.Abs(color.r - color.g) < 0.03f && Mathf.Abs(color.g - color.b) < 0.03f))
			{
				text.color = Color.white;
			}
		}
		EnsureDrag(window);
	}

	private static void EnsureDrag(CustomUIWindow window)
	{
		if (window.frame == null)
		{
			return;
		}
		if (window.frame.dragHandle == null)
		{
			window.frame.dragHandle = window.root.GetComponent<UIDragHandler>();
			if (window.frame.dragHandle == null)
			{
				window.frame.dragHandle = window.root.AddComponent<UIDragHandler>();
			}
		}
		window.frame.dragHandle.enabled = true;
	}

	private static void Lookup()
	{
		if (_background != null && _button != null)
		{
			return;
		}
		_lookedUp = true;
		try
		{
			GameObject panel = StoreUIManager.Instance != null ? StoreUIManager.Instance.closeShutterConfirmationPanel : null;
			if (panel != null)
			{
				Image background = panel.GetComponent<Image>();
				if (background != null && background.sprite != null)
				{
					_background = background.sprite;
				}
				foreach (Image image in panel.GetComponentsInChildren<Image>(true))
				{
					if (image.sprite != null && image.sprite.name == "blue_button_2x")
					{
						_button = image.sprite;
						break;
					}
				}
			}
		}
		catch
		{
		}
		if (_background == null)
		{
			_background = FindSprite("confirmation_dialog_2x");
		}
		if (_button == null)
		{
			_button = FindSprite("blue_button_2x");
		}
	}

	private static Sprite FindSprite(string name)
	{
		try
		{
			foreach (Sprite sprite in Resources.FindObjectsOfTypeAll<Sprite>())
			{
				if (sprite != null && sprite.name == name)
				{
					return sprite;
				}
			}
		}
		catch
		{
		}
		return null;
	}
}
