using UnityEngine;
using UnityEngine.InputSystem;

namespace CookingTrain
{
    /// <summary>Keyboard/mouse and gamepad controls.</summary>
    public static class GameInput
    {
        public static readonly InputAction Move, Look, PadLook, Sprint, Jump, Use, Drop, Swap, Fire, Aim, Reload, Pause, Kit;

        static GameInput()
        {
            Move = new InputAction("Move", InputActionType.Value);
            Move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddBinding("<Gamepad>/leftStick");
            Look = new InputAction("Look", InputActionType.PassThrough, "<Mouse>/delta");
            PadLook = new InputAction("PadLook", InputActionType.Value, "<Gamepad>/rightStick");
            Sprint = Button("Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            Jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            Use = Button("Use", "<Keyboard>/e", "<Gamepad>/buttonWest");
            Drop = Button("Drop", "<Keyboard>/g", "<Gamepad>/buttonEast");
            Swap = Button("Swap", "<Keyboard>/q", "<Gamepad>/buttonNorth");
            Fire = Button("Fire", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            Aim = Button("Aim", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            Reload = Button("Reload", "<Keyboard>/r", "<Gamepad>/dpad/down");
            Kit = Button("Kit", "<Keyboard>/tab", "<Gamepad>/select");
            Pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
        }

        static InputAction Button(string n, params string[] paths)
        {
            var a = new InputAction(n, InputActionType.Button);
            foreach (var p in paths) a.AddBinding(p);
            return a;
        }

        public static void Enable()
        {
            foreach (var a in new[] { Move, Look, PadLook, Sprint, Jump, Use, Drop, Swap, Fire, Aim, Reload, Pause, Kit }) a.Enable();
        }
    }
}
