using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Boatships
{
    /// <summary>The dry dock's controls. Keyboard: W/S or the arrows pick, A/D change category, Enter or Space opens and
    /// buys, Backspace goes back, Q/E and a mouse drag turn the ship, the wheel zooms, Tab leaves (Esc stays the game
    /// menu's). Gamepad: d-pad or left stick, LB/RB, A, B, Y to leave, right stick and triggers for the camera.
    /// Touch: drag to turn, pinch to zoom, tap the screen's buttons.</summary>
    public sealed partial class BoatshipsDryDock
    {
        private const float RepeatDelay = 0.38f, RepeatInterval = 0.085f, StickThreshold = 0.55f;
        private const float KeyTurnSpeed = 75f, PadTurnSpeed = 110f, DragTurn = 0.22f, TouchTurn = 0.16f;
        private const string KeyHintParts =
            "[W/S] Select     [Enter] Open     [A/D] Category     [Drag · Q/E] Turn     [Wheel] Zoom     [Tab] Leave";
        private const string KeyHintChoices =
            "[W/S] Select     [Enter] Buy / fit     [Bksp] Back     [A/D] Category     [Drag · Q/E] Turn     [Wheel] Zoom     [Tab] Leave";
        private const string PadHintParts =
            "[D-pad] Select     [A] Open     [LB/RB] Category     [R-stick] Turn     [LT/RT] Zoom     [Y] Leave";
        private const string PadHintChoices =
            "[D-pad] Select     [A] Buy / fit     [B] Back     [LB/RB] Category     [R-stick] Turn     [LT/RT] Zoom     [Y] Leave";

        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private bool usingPad, dragging;
        private int heldDirection;
        private float nextRepeat, pinchDistance;

        private void ReadInput()
        {
            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if (ui.Confirming) { ReadConfirm(keyboard, pad); return; }
            float dt = Time.unscaledDeltaTime;
            int vertical = 0;
            if (keyboard != null)
            {
                if (keyboard.anyKey.wasPressedThisFrame) UsePad(false);
                if (keyboard.tabKey.wasPressedThisFrame) { Leave(); return; }
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
                    keyboard.spaceKey.wasPressedThisFrame) { Activate(); return; }
                if (keyboard.backspaceKey.wasPressedThisFrame) { Back(); return; }
                if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame) StepCategory(-1);
                else if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) StepCategory(1);
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) vertical = -1;
                else if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) vertical = 1;
                float turn = (keyboard.eKey.isPressed ? 1f : 0f) - (keyboard.qKey.isPressed ? 1f : 0f);
                if (turn != 0f) show.Orbit(turn * KeyTurnSpeed * dt, 0f);
            }
            if (pad != null)
            {
                if (pad.buttonNorth.wasPressedThisFrame) { Leave(); return; }
                if (pad.buttonSouth.wasPressedThisFrame) { UsePad(true); Activate(); return; }
                if (pad.buttonEast.wasPressedThisFrame) { UsePad(true); Back(); return; }
                if (pad.leftShoulder.wasPressedThisFrame) { UsePad(true); StepCategory(-1); }
                else if (pad.rightShoulder.wasPressedThisFrame) { UsePad(true); StepCategory(1); }
                float stick = pad.leftStick.ReadValue().y;
                if (pad.dpad.up.isPressed || stick > StickThreshold) vertical = -1;
                else if (pad.dpad.down.isPressed || stick < -StickThreshold) vertical = 1;
                Vector2 look = pad.rightStick.ReadValue();
                if (look.sqrMagnitude > 0.04f)
                {
                    UsePad(true);
                    // The stick moves the camera: right circles it to the right, up raises the view.
                    show.Orbit(-look.x * PadTurnSpeed * dt, -look.y * PadTurnSpeed * 0.6f * dt);
                }
                float zoom = pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
                if (Mathf.Abs(zoom) > 0.1f) show.Zoom(1f - zoom * 1.2f * dt);
            }
            RepeatStep(vertical);
            ReadPointer();
        }

        /// <summary>One step on a press, then steady steps while it is held.</summary>
        private void RepeatStep(int direction)
        {
            if (direction == 0) { heldDirection = 0; return; }
            float now = Time.unscaledTime;
            if (direction != heldDirection)
            {
                heldDirection = direction;
                nextRepeat = now + RepeatDelay;
                Step(direction);
                return;
            }
            if (now < nextRepeat) return;
            nextRepeat = now + RepeatInterval;
            Step(direction);
        }

        private void ReadConfirm(Keyboard keyboard, Gamepad pad)
        {
            bool yes = (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
                keyboard.spaceKey.wasPressedThisFrame || keyboard.yKey.wasPressedThisFrame)) || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            bool no = (keyboard != null && (keyboard.backspaceKey.wasPressedThisFrame || keyboard.nKey.wasPressedThisFrame)) ||
                (pad != null && pad.buttonEast.wasPressedThisFrame);
            if (yes) Answer(true);
            else if (no) Answer(false);
        }

        /// <summary>A drag that starts off the screen's panels turns the ship; the wheel or a pinch zooms.</summary>
        private void ReadPointer()
        {
            Touchscreen touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.isPressed) { ReadTouch(touch); return; }
            pinchDistance = 0f;
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 position = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
            {
                dragging = !OverUI(position);
                if (dragging) UsePad(false);
            }
            if (dragging && (mouse.leftButton.isPressed || mouse.rightButton.isPressed))
            {
                // Dragging turns the ship with the pointer, as if taking hold of her.
                Vector2 delta = mouse.delta.ReadValue();
                if (delta.sqrMagnitude > 0f) show.Orbit(delta.x * DragTurn, -delta.y * DragTurn * 0.7f);
            }
            else dragging = false;
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f && !OverUI(position)) show.Zoom(scroll > 0f ? 0.88f : 1.14f);
        }

        private void ReadTouch(Touchscreen touch)
        {
            TouchControl first = null, second = null;
            for (int i = 0; i < touch.touches.Count; i++)
            {
                TouchControl finger = touch.touches[i];
                if (!finger.press.isPressed) continue;
                if (first == null) first = finger;
                else { second = finger; break; }
            }
            if (first != null && second != null)
            {
                dragging = false;
                float distance = Vector2.Distance(first.position.ReadValue(), second.position.ReadValue());
                if (pinchDistance > 1f && distance > 1f) show.Zoom(pinchDistance / distance);
                pinchDistance = distance;
                return;
            }
            pinchDistance = 0f;
            TouchControl primary = touch.primaryTouch;
            if (primary.press.wasPressedThisFrame) dragging = !OverUI(primary.position.ReadValue());
            if (!dragging) return;
            Vector2 delta = primary.delta.ReadValue();
            if (delta.sqrMagnitude > 0f) show.Orbit(delta.x * TouchTurn, -delta.y * TouchTurn * 0.7f);
        }

        private bool OverUI(Vector2 position)
        {
            if (EventSystem.current == null) return false;
            uiHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, uiHits);
            return uiHits.Count > 0;
        }

        private void UsePad(bool pad)
        {
            if (usingPad == pad) return;
            usingPad = pad;
            SetHint();
        }

        private void SetHint() =>
            ui.SetHint(usingPad ? choosing ? PadHintChoices : PadHintParts : choosing ? KeyHintChoices : KeyHintParts);
    }
}
