using UnityEngine;
using UnityEngine.UI;

namespace OneLastTime.UI
{
    public sealed class EndingScreen : MonoBehaviour
    {
        private void Start()
        {
            Time.timeScale = 1;
            GameInput.Blocked = false;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            var canvas = new GameObject("Ending", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var title = MenuKit.NewText(canvas.transform, "Title", "THE END", 72, MenuStyle.Dark.normal);
            MenuKit.Stretch(title.rectTransform);
            title.rectTransform.offsetMin = new Vector2(100, 150);
            title.rectTransform.offsetMax = new Vector2(-100, -150);
            var button = MenuKit.AddButton((RectTransform)canvas.transform, "Return to main menu", 28, 70, MenuStyle.Dark,
                () => SceneFader.Ensure().FadeToScene("00_MainMenu"));
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.3f);
            rect.sizeDelta = new Vector2(500, 70);
            button.Select();
        }
    }
}
