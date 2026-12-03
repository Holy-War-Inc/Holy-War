using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HolyWar.UI
{
    // The two halves capture different fingers so walking and looking can overlap.
    internal sealed class FighterInput : IDisposable
    {
        readonly VisualElement field;
        readonly Action<Vector2> tap;
        readonly Button stance, sprint, left, right, fire;
        readonly VisualElement pad, thumb;
        readonly Action cycle;
        int moveId = -1, lookId = -1, touchLean;
        Vector2 moveOrigin, lookOrigin, stick, delta;
        bool dragged, touchSprint;
        public FighterInput(VisualElement field, Action<Vector2> tap, Action cycle)
        {
            this.field = field;
            this.tap = tap;
            this.cycle = cycle;
            pad = field.Q("move-pad");
            thumb = field.Q("move-thumb");
            fire = field.Q<Button>("fire");
            fire.clicked += CenterAction;
            stance = field.Q<Button>("stance");
            sprint = field.Q<Button>("sprint");
            left = field.Q<Button>("lean-left");
            right = field.Q<Button>("lean-right");
            stance.clicked += cycle;
            sprint.clicked += ToggleSprint;
            left.clicked += LeanLeft;
            right.clicked += LeanRight;
            field.RegisterCallback<PointerDownEvent>(Down);
            field.RegisterCallback<PointerMoveEvent>(Move);
            field.RegisterCallback<PointerUpEvent>(Up);
            field.RegisterCallback<PointerCaptureOutEvent>(Lost);
        }

        void CenterAction() => tap(new Vector2(.5f, .5f));
        void DrawStick()
        {
            thumb.style.translate = new Translate(stick.x * 27, -stick.y * 27);
        }

        void ToggleSprint() { touchSprint = !touchSprint; sprint.EnableInClassList("chosen", touchSprint); }
        void LeanLeft() => SetLean(touchLean == -1 ? 0 : -1);
        void LeanRight() => SetLean(touchLean == 1 ? 0 : 1);
        void SetLean(int value)
        {
            touchLean = value;
            left.EnableInClassList("chosen", value == -1);
            right.EnableInClassList("chosen", value == 1);
        }

        public void Read(out Vector2 move, out Vector2 look, out bool run, out int lean)
        {
            var k = Keyboard.current;
            move = stick;
            if (k != null)
                move += new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
                    (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
            move = Vector2.ClampMagnitude(move, 1);
            look = delta;
            delta = Vector2.zero;
            run = touchSprint || k?.leftShiftKey.isPressed == true;
            lean = k?.qKey.isPressed == true ? -1 : k?.eKey.isPressed == true ? 1 : touchLean;
            if (k?.cKey.wasPressedThisFrame == true) cycle();
        }

        void Down(PointerDownEvent e)
        {
            if (e.target != field || e.button != 0) return;
            Vector2 p = field.WorldToLocal(e.position);
            if (e.pointerType == UnityEngine.UIElements.PointerType.touch && p.x < field.layout.width * .43f)
            {
                if (moveId >= 0) return;
                moveId = e.pointerId;
                moveOrigin = p;
                pad.style.left = p.x - pad.layout.width * .5f;
                pad.style.top = p.y - pad.layout.height * .5f;
                pad.style.bottom = StyleKeyword.Auto;
            }
            else
            {
                if (lookId >= 0) return;
                lookId = e.pointerId;
                lookOrigin = p;
                dragged = false;
            }
            field.CapturePointer(e.pointerId);
        }

        void Move(PointerMoveEvent e)
        {
            Vector2 p = field.WorldToLocal(e.position);
            if (e.pointerId == moveId)
            {
                stick = Vector2.ClampMagnitude((p - moveOrigin) / 52f, 1);
                stick.y *= -1;
                DrawStick();
            }
            if (e.pointerId != lookId) return;
            dragged |= (p - lookOrigin).sqrMagnitude > 16;
            if (dragged) delta += (Vector2)e.deltaPosition * (120f / Mathf.Max(field.layout.height, 1));
        }

        void Up(PointerUpEvent e)
        {
            if (e.pointerId == lookId && !dragged)
            {
                Vector2 p = field.WorldToLocal(e.position);
                tap(new Vector2(p.x / field.layout.width, 1 - p.y / field.layout.height));
            }
            if (field.HasPointerCapture(e.pointerId)) field.ReleasePointer(e.pointerId);
            ResetPointer(e.pointerId);
        }

        void Lost(PointerCaptureOutEvent e) => ResetPointer(e.pointerId);
        void ResetPointer(int id)
        {
            if (moveId == id)
            {
                moveId = -1;
                stick = Vector2.zero;
                DrawStick();
                pad.style.left = pad.style.top = pad.style.bottom = StyleKeyword.Null;
            }
            if (lookId == id) lookId = -1;
        }

        public void Reset()
        {
            foreach (int id in new[] {moveId, lookId})
                if (id >= 0 && field.HasPointerCapture(id)) field.ReleasePointer(id);
            moveId = lookId = -1;
            stick = delta = Vector2.zero;
            touchSprint = false;
            sprint.RemoveFromClassList("chosen");
            SetLean(0);
        }

        public void Dispose()
        {
            Reset();
            fire.clicked -= CenterAction;
            stance.clicked -= cycle;
            sprint.clicked -= ToggleSprint;
            left.clicked -= LeanLeft;
            right.clicked -= LeanRight;
            field.UnregisterCallback<PointerDownEvent>(Down);
            field.UnregisterCallback<PointerMoveEvent>(Move);
            field.UnregisterCallback<PointerUpEvent>(Up);
            field.UnregisterCallback<PointerCaptureOutEvent>(Lost);
        }
    }
}
