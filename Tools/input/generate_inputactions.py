"""Generate Assets/Data/Input/LastDelivery.inputactions.

The input map is data: edit the bindings below and rerun this script rather than
hand-editing the JSON. IDs are derived from action names with uuid5, so they stay
stable between runs and Unity references don't break.

Usage: python Tools/input/generate_inputactions.py [output_path]
"""
import json
import os
import sys
import uuid

NS = uuid.UUID("6f1c2a52-6f5e-4c2b-9c1e-1948ab0c0de1")
KM, GP = "Keyboard&Mouse", "Gamepad"


def gid(*parts):
    return str(uuid.uuid5(NS, "/".join(parts)))


def binding(map_name, action, path, group, name="", processors="", composite=False, part=False, key=None):
    return {"name": name, "id": gid(map_name, action, *(key or (path,))), "path": path, "interactions": "",
            "processors": processors, "groups": group, "action": action,
            "isComposite": composite, "isPartOfComposite": part}


def make_map(name, actions):
    m = {"name": name, "id": gid(name), "actions": [], "bindings": []}
    for action, action_type, control, binds in actions:
        m["actions"].append({"name": action, "type": action_type, "id": gid(name, action),
                             "expectedControlType": control, "processors": "", "interactions": "",
                             "initialStateCheck": action_type == "Value"})
        for b in binds:
            if b[0] == "2d":
                _, cname, parts, group = b
                m["bindings"].append(binding(name, action, "2DVector(mode=2)", "", cname, composite=True, key=(cname,)))
                for part_name, path in parts:
                    m["bindings"].append(binding(name, action, path, group, part_name, part=True, key=(cname, part_name)))
            elif b[0] == "1d":
                _, cname, negative, positive, group = b
                m["bindings"].append(binding(name, action, "1DAxis", "", cname, composite=True, key=(cname,)))
                for part_name, path in (("negative", negative), ("positive", positive)):
                    m["bindings"].append(binding(name, action, path, group, part_name, part=True, key=(cname, part_name)))
            else:
                path, group, *proc = b
                m["bindings"].append(binding(name, action, path, group, processors=proc[0] if proc else ""))
    return m


WASD = ("2d", "WASD", [("up", "<Keyboard>/w"), ("down", "<Keyboard>/s"),
                       ("left", "<Keyboard>/a"), ("right", "<Keyboard>/d")], KM)

# (action, type, expected control, bindings). Mouse look and stick look are separate actions:
# mouse delta is per frame, stick deflection is per second, so code scales them differently.
MAPS = [
    make_map("OnFoot", [
        ("Move", "Value", "Vector2", [WASD, ("<Gamepad>/leftStick", GP)]),
        ("Look", "Value", "Vector2", [("<Mouse>/delta", KM)]),
        ("LookStick", "Value", "Vector2", [("<Gamepad>/rightStick", GP, "stickDeadzone")]),
        ("Sprint", "Button", "Button", [("<Keyboard>/leftShift", KM), ("<Gamepad>/leftStickPress", GP)]),
        ("Jump", "Button", "Button", [("<Keyboard>/space", KM), ("<Gamepad>/buttonSouth", GP)]),
        ("Crouch", "Button", "Button", [("<Keyboard>/c", KM), ("<Gamepad>/rightStickPress", GP)]),
        ("Cover", "Button", "Button", [("<Keyboard>/q", KM), ("<Gamepad>/rightShoulder", GP)]),
        ("Aim", "Button", "Button", [("<Mouse>/rightButton", KM), ("<Gamepad>/leftTrigger", GP)]),
        ("Fire", "Button", "Button", [("<Mouse>/leftButton", KM), ("<Gamepad>/rightTrigger", GP)]),
        ("Reload", "Button", "Button", [("<Keyboard>/r", KM), ("<Gamepad>/buttonWest", GP)]),
        ("Melee", "Button", "Button", [("<Keyboard>/v", KM), ("<Gamepad>/buttonEast", GP)]),
        ("Interact", "Button", "Button", [("<Keyboard>/e", KM), ("<Gamepad>/dpad/up", GP)]),
        ("EnterVehicle", "Button", "Button", [("<Keyboard>/f", KM), ("<Gamepad>/buttonNorth", GP)]),
        ("NextWeapon", "Button", "Button", [("<Mouse>/scroll/up", KM), ("<Gamepad>/dpad/right", GP)]),
        ("PreviousWeapon", "Button", "Button", [("<Mouse>/scroll/down", KM), ("<Gamepad>/dpad/left", GP)]),
        ("Holster", "Button", "Button", [("<Keyboard>/h", KM), ("<Gamepad>/dpad/down", GP)]),
    ]),
    make_map("Vehicle", [
        ("Throttle", "Value", "Axis", [("<Keyboard>/w", KM), ("<Gamepad>/rightTrigger", GP)]),
        ("Brake", "Value", "Axis", [("<Keyboard>/s", KM), ("<Gamepad>/leftTrigger", GP)]),
        ("Steer", "Value", "Axis", [("1d", "AD", "<Keyboard>/a", "<Keyboard>/d", KM), ("<Gamepad>/leftStick/x", GP)]),
        ("Handbrake", "Button", "Button", [("<Keyboard>/space", KM), ("<Gamepad>/rightShoulder", GP)]),
        ("Horn", "Button", "Button", [("<Keyboard>/h", KM), ("<Gamepad>/leftStickPress", GP)]),
        ("LookBehind", "Button", "Button", [("<Keyboard>/c", KM), ("<Gamepad>/rightStickPress", GP)]),
        ("Look", "Value", "Vector2", [("<Mouse>/delta", KM)]),
        ("LookStick", "Value", "Vector2", [("<Gamepad>/rightStick", GP, "stickDeadzone")]),
        ("ExitVehicle", "Button", "Button", [("<Keyboard>/f", KM), ("<Gamepad>/buttonNorth", GP)]),
    ]),
    make_map("UI", [
        ("Pause", "Button", "Button", [("<Keyboard>/escape", KM), ("<Gamepad>/start", GP)]),
        ("Navigate", "PassThrough", "Vector2", [WASD, ("<Gamepad>/leftStick", GP), ("<Gamepad>/dpad", GP)]),
        ("Submit", "Button", "Button", [("<Keyboard>/enter", KM), ("<Gamepad>/buttonSouth", GP)]),
        ("Cancel", "Button", "Button", [("<Keyboard>/escape", KM), ("<Gamepad>/buttonEast", GP)]),
        ("Point", "PassThrough", "Vector2", [("<Mouse>/position", KM)]),
        ("Click", "PassThrough", "Button", [("<Mouse>/leftButton", KM)]),
    ]),
    make_map("Debug", [
        ("ToggleNoirGrade", "Button", "Button", [("<Keyboard>/f8", KM)]),
        ("CycleQuality", "Button", "Button", [("<Keyboard>/f9", KM)]),
        ("ToggleFrameStats", "Button", "Button", [("<Keyboard>/f3", KM)]),
        ("RestartScene", "Button", "Button", [("<Keyboard>/f5", KM)]),
        ("NextScene", "Button", "Button", [("<Keyboard>/f10", KM)]),
        ("ToggleTelemetry", "Button", "Button", [("<Keyboard>/f4", KM)]),
        ("ToggleRain", "Button", "Button", [("<Keyboard>/f7", KM)]),
    ]),
]

DOC = {
    "version": 1,
    "name": "LastDelivery",
    "maps": MAPS,
    "controlSchemes": [
        {"name": KM, "bindingGroup": KM, "devices": [
            {"devicePath": "<Keyboard>", "isOptional": False, "isOR": False},
            {"devicePath": "<Mouse>", "isOptional": False, "isOR": False}]},
        {"name": GP, "bindingGroup": GP, "devices": [
            {"devicePath": "<Gamepad>", "isOptional": False, "isOR": False}]},
    ],
}

if __name__ == "__main__":
    here = os.path.dirname(os.path.abspath(__file__))
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
        here, "..", "..", "Assets", "Data", "Input", "LastDelivery.inputactions")
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, "w", newline="\n", encoding="utf-8") as f:
        f.write(json.dumps(DOC, indent=4) + "\n")
    print("wrote", os.path.normpath(out))
