using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PA.TileWord
{
    /// <summary>
    /// Một ô chữ trên board xếp tầng (hoặc trong khay sau khi chọn sai).
    /// Chỉ ô ở lớp trên cùng (không bị ô nào đè) mới sáng và chọn được; ô bị đè tối đi.
    /// </summary>
    public class LetterTile : MonoBehaviour, IPointerDownHandler
    {
        public static readonly Color NormalColor = Color.white;
        public static readonly Color WrongColor = new Color(1f, 0.55f, 0.5f, 1f);
        public static readonly Color LetterColor = new Color32(107, 58, 30, 255);
        public static readonly Color CoveredColor = new Color(0.5f, 0.5f, 0.54f, 1f);
        public static readonly Color CoveredLetterColor = new Color(0.27f, 0.17f, 0.12f, 1f);

        public char Letter;
        public int Row;
        public int Col;
        /// <summary>Lớp (0 = dưới cùng).</summary>
        public int Layer;
        /// <summary>Toạ độ lưới theo nửa ô: hai ô đè nhau khi lệch nhau dưới 2 đơn vị cả 2 chiều.</summary>
        public int GX;
        public int GY;
        public RectTransform Rect;
        public Image Background;
        public TextMeshProUGUI Label;

        /// <summary>Đã rời board (đang bay về từ / khay). Không nhận tap nữa.</summary>
        public bool Used;

        /// <summary>v4: số lần còn dùng được (ô bảng chữ), nhãn số góc dưới phải, ô nằm trong khay.</summary>
        public int Uses;
        public TextMeshProUGUI CountLabel;
        public bool InTray;

        /// <summary>Ở lớp trên cùng (không bị đè): sáng và nhận tap.</summary>
        public bool Free { get; private set; }

        public System.Action<LetterTile> Tapped;
        public System.Action<LetterTile> Landed;

        private Coroutine _move;
        private Coroutine _tint;
        private Coroutine _nudge;

        /// <summary>Sáng (lớp trên cùng) hoặc tối (bị đè). <paramref name="instant"/> = đổi ngay, không tween.</summary>
        public void SetFree(bool free, bool instant)
        {
            if (Free == free && !instant) return;
            Free = free;
            if (_tint != null)
            {
                StopCoroutine(_tint);
                _tint = null;
            }
            if (instant || !gameObject.activeInHierarchy)
            {
                ApplyTint(free ? 1f : 0f);
                return;
            }
            _tint = StartCoroutine(TintRoutine(free ? 1f : 0f));
        }

        private float _brightness = -1f;

        private void ApplyTint(float k)
        {
            _brightness = k;
            Background.color = Color.Lerp(CoveredColor, NormalColor, k);
            Label.color = Color.Lerp(CoveredLetterColor, LetterColor, k);
        }

        private IEnumerator TintRoutine(float to)
        {
            float from = _brightness < 0f ? 1f - to : _brightness;
            float time = 0f;
            const float duration = 0.25f;
            while (time < duration)
            {
                time += Time.deltaTime;
                if (Used) yield break;
                ApplyTint(Mathf.Lerp(from, to, Mathf.Clamp01(time / duration)));
                yield return null;
            }
            ApplyTint(to);
            _tint = null;
        }

        /// <summary>Lắc nhẹ khi chạm ô đang bị đè (không chọn được).</summary>
        public void Nudge()
        {
            if (_move != null || _nudge != null) return;
            _nudge = StartCoroutine(NudgeRoutine());
        }

        private IEnumerator NudgeRoutine()
        {
            Vector2 basePos = Rect.anchoredPosition;
            float time = 0f;
            const float duration = 0.25f;
            while (time < duration)
            {
                time += Time.deltaTime;
                if (Used || _move != null) break;
                float k = 1f - Mathf.Clamp01(time / duration);
                Rect.anchoredPosition = basePos + new Vector2(Mathf.Sin(time * 60f) * 8f * k, 0f);
                yield return null;
            }
            if (!Used && _move == null) Rect.anchoredPosition = basePos;
            _nudge = null;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (Tapped != null) Tapped(this);
        }

        /// <summary>Rơi tới vị trí <paramref name="target"/> (anchoredPosition) sau <paramref name="delay"/> giây; hủy lần rơi trước.</summary>
        public void FallTo(Vector2 from, Vector2 target, float delay, float duration)
        {
            StopMove();
            Rect.anchoredPosition = from;
            _move = StartCoroutine(FallRoutine(from, target, delay, duration));
        }

        /// <summary>Ô mới xuất hiện tại chỗ: phóng to từ 0 (không bay ngang qua khay/header).</summary>
        public void PopIn(float delay)
        {
            Rect.localScale = Vector3.zero;
            StartCoroutine(PopRoutine(delay));
        }

        private IEnumerator PopRoutine(float delay)
        {
            float time = -delay;
            const float duration = 0.25f;
            while (time < duration)
            {
                time += Time.deltaTime;
                if (Used) yield break;
                float s = time <= 0f ? 0f : PATween.OutBack(Mathf.Clamp01(time / duration));
                Rect.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (!Used) Rect.localScale = Vector3.one;
        }

        public void StopMove()
        {
            if (_tint != null)
            {
                StopCoroutine(_tint);
                _tint = null;
            }
            if (_nudge != null)
            {
                StopCoroutine(_nudge);
                _nudge = null;
            }
            if (_move != null)
            {
                StopCoroutine(_move);
                _move = null;
            }
        }

        private IEnumerator FallRoutine(Vector2 from, Vector2 target, float delay, float duration)
        {
            float time = -delay;
            bool landed = false;
            while (time < duration)
            {
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / duration);
                Rect.anchoredPosition = Vector2.LerpUnclamped(from, target, PATween.OutBounce(t));
                // OutBounce chạm đích ở t = 0.7.
                if (!landed && t >= 0.7f)
                {
                    landed = true;
                    if (Landed != null) Landed(this);
                }
                yield return null;
            }
            Rect.anchoredPosition = target;
            _move = null;
        }
    }
}
