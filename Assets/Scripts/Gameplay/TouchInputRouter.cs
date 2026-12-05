using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    public enum TouchSamplePhase
    {
        Began,
        Moved,
        Stationary,
        Ended,
        Canceled
    }

    /// <summary>
    /// 一帧里一根手指的状态。和 UnityEngine.Touch 解耦，EditMode 测试可以直接构造触摸序列。
    /// </summary>
    public readonly struct TouchSample
    {
        public TouchSample(int fingerId, TouchSamplePhase phase, Vector2 position)
        {
            FingerId = fingerId;
            Phase = phase;
            Position = position;
        }

        public int FingerId { get; }
        public TouchSamplePhase Phase { get; }
        public Vector2 Position { get; }
    }

    public enum TouchGestureKind
    {
        None,
        Tap,
        SwipeUp,
        SwipeHorizontal,
        LongPress
    }

    public readonly struct TouchGestureEvent
    {
        public TouchGestureEvent(TouchGestureKind kind, int direction, Vector2 start, Vector2 position)
        {
            Kind = kind;
            Direction = direction;
            Start = start;
            Position = position;
        }

        public TouchGestureKind Kind { get; }
        /// <summary>横滑方向：-1 向左，1 向右；其余手势为 0。</summary>
        public int Direction { get; }
        public Vector2 Start { get; }
        public Vector2 Position { get; }
    }

    /// <summary>
    /// 阈值都按屏幕高度的比例给出，不同分辨率和 DPI 的手机手感一致。
    /// </summary>
    public sealed class TouchInputSettings
    {
        public float SwipeMinHeightFraction = 0.07f;
        public float TapMaxMoveHeightFraction = 0.035f;
        public float LongPressSeconds = 0.35f;
        public float JoystickRadiusHeightFraction = 0.11f;
        public float JoystickDeadZone = 0.2f;
        /// <summary>左半屏归摇杆，右半屏归手势。</summary>
        public float JoystickScreenFraction = 0.5f;
    }

    /// <summary>
    /// 每帧输出。脉冲量（攻击、重击、冲刺、弹反）只在识别出手势的那一帧为 true。
    /// </summary>
    public struct TouchFrameOutput
    {
        public float Move;
        public bool Attack;
        public bool HeavyAttack;
        public bool Dash;
        public int DashDirection;
        public bool Parry;
        public bool JoystickActive;
        public Vector2 JoystickOrigin;
        public Vector2 JoystickKnob;
        public bool AnyTouch;
    }

    /// <summary>
    /// 触摸路由：左半屏浮动摇杆负责移动，右半屏手势负责出招。
    /// 点击 = 攻击，上滑 = 重击，横滑 = 冲刺（带方向），长按 = 弹反（按住到阈值立即触发，不等松手）。
    /// 支持左右两根手指同时操作；每根手指至多产生一个手势。
    /// </summary>
    public sealed class TouchInputRouter
    {
        private sealed class GestureFinger
        {
            public Vector2 Start;
            public Vector2 Last;
            public float StartTime;
            public float MaxMove;
            public bool Resolved;
        }

        private readonly TouchInputSettings _settings;
        private readonly Dictionary<int, GestureFinger> _gestureFingers = new Dictionary<int, GestureFinger>();
        private readonly List<TouchGestureEvent> _events = new List<TouchGestureEvent>();
        private readonly List<int> _scratch = new List<int>();
        private int _joystickFinger = -1;
        private Vector2 _joystickOrigin;
        private Vector2 _joystickKnob;

        public TouchInputRouter(TouchInputSettings settings = null)
        {
            _settings = settings ?? new TouchInputSettings();
        }

        public TouchInputSettings Settings => _settings;
        /// <summary>本帧识别出的手势，供墨迹反馈使用。</summary>
        public IReadOnlyList<TouchGestureEvent> Events => _events;
        /// <summary>右半屏仍按着、尚未判定的手指，用于长按蓄墨的进度反馈。</summary>
        public int PendingGestureCount
        {
            get
            {
                var count = 0;
                foreach (var finger in _gestureFingers.Values)
                {
                    if (!finger.Resolved) count++;
                }

                return count;
            }
        }

        public float JoystickRadius(Vector2 screenSize)
        {
            return Mathf.Max(1f, screenSize.y * _settings.JoystickRadiusHeightFraction);
        }

        /// <summary>长按进度 0~1；没有待定手指时为 0。</summary>
        public float LongPressProgress(float now, out Vector2 position)
        {
            position = Vector2.zero;
            var best = 0f;
            foreach (var finger in _gestureFingers.Values)
            {
                if (finger.Resolved) continue;
                var progress = Mathf.Clamp01((now - finger.StartTime) / Mathf.Max(0.01f, _settings.LongPressSeconds));
                if (progress >= best)
                {
                    best = progress;
                    position = finger.Last;
                }
            }

            return best;
        }

        public void Reset()
        {
            _gestureFingers.Clear();
            _events.Clear();
            _joystickFinger = -1;
        }

        public TouchFrameOutput Process(IReadOnlyList<TouchSample> touches, float now, Vector2 screenSize)
        {
            _events.Clear();
            var output = new TouchFrameOutput();
            var height = Mathf.Max(1f, screenSize.y);
            var swipeMin = height * _settings.SwipeMinHeightFraction;
            var tapMaxMove = height * _settings.TapMaxMoveHeightFraction;
            var splitX = screenSize.x * _settings.JoystickScreenFraction;

            if (touches != null)
            {
                for (var i = 0; i < touches.Count; i++)
                {
                    var touch = touches[i];
                    output.AnyTouch = true;
                    if (touch.FingerId == _joystickFinger)
                    {
                        UpdateJoystick(touch);
                        continue;
                    }

                    if (_gestureFingers.TryGetValue(touch.FingerId, out var finger))
                    {
                        UpdateGesture(touch, finger, now, swipeMin, tapMaxMove);
                        continue;
                    }

                    if (touch.Phase != TouchSamplePhase.Began)
                    {
                        // 没见过 Began 的手指（例如落在 UI 按钮上被上层过滤）不参与战斗输入。
                        continue;
                    }

                    if (touch.Position.x < splitX)
                    {
                        if (_joystickFinger < 0)
                        {
                            _joystickFinger = touch.FingerId;
                            _joystickOrigin = touch.Position;
                            _joystickKnob = touch.Position;
                        }
                    }
                    else
                    {
                        _gestureFingers[touch.FingerId] = new GestureFinger
                        {
                            Start = touch.Position,
                            Last = touch.Position,
                            StartTime = now
                        };
                    }
                }
            }

            ResolveLongPresses(now, tapMaxMove);

            if (_joystickFinger >= 0)
            {
                var radius = JoystickRadius(screenSize);
                var delta = Vector2.ClampMagnitude(_joystickKnob - _joystickOrigin, radius);
                var x = delta.x / radius;
                var magnitude = Mathf.Abs(x);
                var dead = Mathf.Clamp01(_settings.JoystickDeadZone);
                output.Move = magnitude <= dead ? 0f : Mathf.Sign(x) * Mathf.Clamp01((magnitude - dead) / (1f - dead));
                output.JoystickActive = true;
                output.JoystickOrigin = _joystickOrigin;
                output.JoystickKnob = _joystickOrigin + delta;
            }

            foreach (var gesture in _events)
            {
                switch (gesture.Kind)
                {
                    case TouchGestureKind.Tap:
                        output.Attack = true;
                        break;
                    case TouchGestureKind.SwipeUp:
                        output.HeavyAttack = true;
                        break;
                    case TouchGestureKind.SwipeHorizontal:
                        output.Dash = true;
                        output.DashDirection = gesture.Direction;
                        break;
                    case TouchGestureKind.LongPress:
                        output.Parry = true;
                        break;
                }
            }

            return output;
        }

        private void UpdateJoystick(TouchSample touch)
        {
            if (touch.Phase == TouchSamplePhase.Ended || touch.Phase == TouchSamplePhase.Canceled)
            {
                _joystickFinger = -1;
                return;
            }

            _joystickKnob = touch.Position;
        }

        private void UpdateGesture(TouchSample touch, GestureFinger finger, float now, float swipeMin, float tapMaxMove)
        {
            finger.Last = touch.Position;
            var delta = touch.Position - finger.Start;
            finger.MaxMove = Mathf.Max(finger.MaxMove, delta.magnitude);

            if (!finger.Resolved && delta.magnitude >= swipeMin)
            {
                finger.Resolved = true;
                if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                {
                    _events.Add(new TouchGestureEvent(
                        TouchGestureKind.SwipeHorizontal,
                        delta.x >= 0f ? 1 : -1,
                        finger.Start,
                        touch.Position));
                }
                else if (delta.y > 0f)
                {
                    _events.Add(new TouchGestureEvent(TouchGestureKind.SwipeUp, 0, finger.Start, touch.Position));
                }
                // 下滑没有绑定招式，吞掉以免松手时误判成点击。
            }

            if (touch.Phase == TouchSamplePhase.Ended)
            {
                if (!finger.Resolved && finger.MaxMove <= swipeMin)
                {
                    if (now - finger.StartTime >= _settings.LongPressSeconds && finger.MaxMove <= tapMaxMove)
                    {
                        _events.Add(new TouchGestureEvent(TouchGestureKind.LongPress, 0, finger.Start, touch.Position));
                    }
                    else
                    {
                        _events.Add(new TouchGestureEvent(TouchGestureKind.Tap, 0, finger.Start, touch.Position));
                    }
                }

                _gestureFingers.Remove(touch.FingerId);
            }
            else if (touch.Phase == TouchSamplePhase.Canceled)
            {
                _gestureFingers.Remove(touch.FingerId);
            }
        }

        private void ResolveLongPresses(float now, float tapMaxMove)
        {
            _scratch.Clear();
            foreach (var pair in _gestureFingers)
            {
                var finger = pair.Value;
                if (!finger.Resolved
                    && now - finger.StartTime >= _settings.LongPressSeconds
                    && finger.MaxMove <= tapMaxMove)
                {
                    _scratch.Add(pair.Key);
                }
            }

            foreach (var id in _scratch)
            {
                var finger = _gestureFingers[id];
                finger.Resolved = true;
                _events.Add(new TouchGestureEvent(TouchGestureKind.LongPress, 0, finger.Start, finger.Last));
            }
        }
    }
}
