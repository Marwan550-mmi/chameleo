using UnityEngine;
using UnityEngine.InputSystem;

namespace Chameleo
{
    /// <summary>Commandes d'un personnage pour une image : les mêmes pour un humain (clavier, manette, téléphone) et un bot.</summary>
    public struct CharacterInputFrame
    {
        public Vector2 move;
        public bool jumpPressed;
        public bool jumpHeld;
        public bool tonguePressed;
        public bool powerPressed;
        public bool camouflageHeld;
    }

    public enum ControllerKind { Bot, Keyboard, Gamepad, Phone, Scripted }

    /// <summary>Source de commandes branchée sur un personnage.</summary>
    public interface ICharacterInputSource
    {
        /// <summary>Faux quand le joueur est déconnecté : le bot reprend la main.</summary>
        bool IsActive { get; }
        ControllerKind Kind { get; }
        string Label { get; }
        CharacterInputFrame Read();
    }

    /// <summary>Convertit des boutons « maintenus » en appuis (fronts montants), une fois par image.</summary>
    public class ButtonEdges
    {
        bool jump, tongue, power;
        int frame = -1;
        CharacterInputFrame cached;

        public CharacterInputFrame Build(Vector2 move, bool jumpHeld, bool tongueHeld, bool powerHeld, bool camoHeld)
        {
            if (frame == Time.frameCount) return cached;
            frame = Time.frameCount;
            cached = new CharacterInputFrame
            {
                move = Vector2.ClampMagnitude(move, 1f),
                jumpHeld = jumpHeld,
                jumpPressed = jumpHeld && !jump,
                tonguePressed = tongueHeld && !tongue,
                powerPressed = powerHeld && !power,
                camouflageHeld = camoHeld
            };
            jump = jumpHeld; tongue = tongueHeld; power = powerHeld;
            return cached;
        }

        /// <summary>Tout relâché : le prochain appui compte comme un appui neuf.</summary>
        public void Reset()
        {
            jump = tongue = power = false;
            frame = -1;
        }
    }

    /// <summary>Clavier (deux schémas) pour tester sur l'ordinateur sans téléphone.</summary>
    public class KeyboardInputSource : ICharacterInputSource
    {
        readonly int scheme;
        readonly ButtonEdges edges = new ButtonEdges();

        public KeyboardInputSource(int scheme) { this.scheme = scheme; }

        public bool IsActive => Keyboard.current != null;
        public ControllerKind Kind => ControllerKind.Keyboard;
        public string Label => scheme == 0 ? "Clavier ZQSD" : "Clavier flèches";

        public CharacterInputFrame Read()
        {
            var k = Keyboard.current;
            if (k == null) return default;
            Vector2 m;
            if (scheme == 0)
            {
                // Clavier français (ZQSD) et anglais (WASD) acceptés.
                m = new Vector2(Axis(k.dKey, k.aKey) + Axis(null, k.qKey), Axis(k.wKey, k.sKey) + Axis(k.zKey, null));
                return edges.Build(m, k.spaceKey.isPressed, k.eKey.isPressed, k.fKey.isPressed || k.rKey.isPressed,
                    k.leftShiftKey.isPressed || k.cKey.isPressed);
            }
            m = new Vector2(Axis(k.rightArrowKey, k.leftArrowKey), Axis(k.upArrowKey, k.downArrowKey));
            return edges.Build(m, k.numpad0Key.isPressed || k.jKey.isPressed, k.numpad1Key.isPressed || k.kKey.isPressed,
                k.numpad2Key.isPressed || k.lKey.isPressed, k.numpad3Key.isPressed || k.mKey.isPressed);
        }

        static float Axis(UnityEngine.InputSystem.Controls.KeyControl plus, UnityEngine.InputSystem.Controls.KeyControl minus)
            => (plus != null && plus.isPressed ? 1f : 0f) - (minus != null && minus.isPressed ? 1f : 0f);
    }

    /// <summary>Manette (utile pour tester ; la manette prévue en jeu reste le téléphone).</summary>
    public class GamepadInputSource : ICharacterInputSource
    {
        readonly int index;
        readonly ButtonEdges edges = new ButtonEdges();

        public GamepadInputSource(int index) { this.index = index; }

        Gamepad Pad => index < Gamepad.all.Count ? Gamepad.all[index] : null;
        public bool IsActive => Pad != null;
        public ControllerKind Kind => ControllerKind.Gamepad;
        public string Label => $"Manette {index + 1}";

        public CharacterInputFrame Read()
        {
            var p = Pad;
            if (p == null) return default;
            return edges.Build(p.leftStick.ReadValue(), p.buttonSouth.isPressed, p.buttonWest.isPressed, p.buttonNorth.isPressed,
                p.leftShoulder.isPressed || p.rightTrigger.ReadValue() > 0.4f);
        }
    }

    /// <summary>Commandes écrites par un bot (ou par un test) à chaque image.</summary>
    public class ProgrammableInputSource : ICharacterInputSource
    {
        readonly ButtonEdges edges = new ButtonEdges();
        readonly ControllerKind kind;
        public Vector2 Move;
        public bool Jump, Tongue, Power, Camouflage;

        public ProgrammableInputSource(ControllerKind kind = ControllerKind.Bot) { this.kind = kind; }

        public bool IsActive => true;
        public ControllerKind Kind => kind;
        public string Label => kind == ControllerKind.Bot ? "Bot" : "Test";

        public void Clear() { Move = Vector2.zero; Jump = Tongue = Power = Camouflage = false; }

        public CharacterInputFrame Read() => edges.Build(Move, Jump, Tongue, Power, Camouflage);
    }
}
