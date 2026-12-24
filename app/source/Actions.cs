using System;
using System.Collections.Generic;

// One thing Star Citizen can do. Name is the text on the tile, Label the full name in the picker, Maps every section of the
// game's file it has to be bound in. Hold: the game needs a long press; otherwise the radio's 200 ms tap is enough.
// With: ids of companion actions that always travel with it to the same button, or null.
class GameAction {
  public string Id, Name, Label, Group, Action; public string[] Maps, With; public bool Hold;
}

// The actions a pilot can pick. They come from the game's own default profile.
static class Actions {
  public static readonly List<GameAction> All = new List<GameAction>();
  static string group;
  public static GameAction Find(string id) { return All.Find(delegate(GameAction a) { return a.Id == id; }); }
  public static GameAction ByGame(string action) { return All.Find(delegate(GameAction a) { return a.Action == action; }); }

  // Everything one control does: the action itself, then its companions
  public static List<GameAction> Job(GameAction a) {
    var l = new List<GameAction> { a }; if (a.With != null) foreach (string id in a.With) l.Add(Find(id)); return l;
  }

  // The game's own action name is also the id: it is unique here and does not change when a name or label does
  static void Add(bool hold, string name, string action, string label, string[] maps) { All.Add(new GameAction { Id = action, Name = name, Label = label, Group = group, Action = action, Maps = maps, Hold = hold }); }
  static void Tap(string name, string action, string label, params string[] maps) { Add(false, name, action, label, maps); }
  static void Hold(string name, string action, string label, params string[] maps) { Add(true, name, action, label, maps); }
  static void With(params string[] ids) { All[All.Count - 1].With = ids; }   // for the action added last

  static Actions() {
    string m = "spaceship_movement", seat = "seat_general";
    group = "Flight";
    Hold("Boost", "v_afterburner", "Boost while held, in a ship or a ground vehicle", m); With("v_boost");
    Hold("Brake", "v_space_brake", "Brake while held, in a ship or a ground vehicle", m); With("v_brake");
    Tap("Decouple", "v_ifcs_vector_decoupling_toggle", "Decoupled flight on or off", m);
    Tap("SCM / NAV", "v_master_mode_cycle", "Switch between combat (SCM) and travel (NAV) mode", m);
    Tap("SCM", "v_master_mode_set_scm", "Go to combat mode (SCM)", m);
    Tap("NAV", "v_master_mode_set_nav", "Go to travel mode (NAV)", m);
    Hold("Quantum", "v_toggle_qdrive_engagement", "Start quantum travel (hold; a quick tap does nothing)", "spaceship_quantum");
    Tap("Jump", "v_toggle_jump_request", "Ask to enter a jump point", m);
    Tap("Cruise", "v_ifcs_throttle_swap_mode", "Cruise control on or off", m);
    Tap("Limiter", "v_ifcs_speed_limiter_toggle", "Speed limiter on or off", m);
    Tap("VTOL", "v_vtol_toggle", "Vertical thrusters (VTOL) on or off", m);
    Tap("Transform", "v_transform_cycle", "Fold or unfold the ship's wings or body", m);
    Tap("G-safe", "v_ifcs_toggle_gforce_safety", "G-force safety on or off", m);
    Tap("ESP", "v_ifcs_toggle_esp", "Aim smoothing (ESP) on or off", m);
    Tap("Lock turn", "v_lock_rotation", "Lock or unlock turning", m, "vehicle_driver");

    group = "Modes";
    Tap("Mode", "v_operator_mode_cycle_forward", "Next seat mode (guns, missiles, scanning and so on)", seat);
    Tap("Guns", "v_set_guns_mode", "Go to guns mode", seat);
    Tap("Missile", "v_toggle_missile_mode", "Missile mode on or off", seat);
    Tap("Scan mode", "v_toggle_scan_mode", "Scanning mode on or off", seat);
    Tap("QT mode", "v_toggle_quantum_mode", "Quantum travel mode on or off", seat);
    Tap("Mine mode", "v_toggle_mining_mode", "Mining mode on or off", seat);
    Tap("Salv mode", "v_toggle_salvage_mode", "Salvage mode on or off", seat);

    group = "Weapons"; string w = "spaceship_weapons";
    // One trigger for every seat mode. It has to be held: guns, scanning and quantum travel need that, and the others also work held.
    Hold("Fire / QT", "v_weapon_preset_attack", "Trigger for every mode: guns, missiles, quantum, scan, mining, salvage (hold)", w);
    With("v_toggle_qdrive_engagement", "v_scanning_trigger_scan", "v_toggle_mining_laser_fire", "v_salvage_toggle_fire_focused", "v_weapon_toggle_launch_missile");
    Hold("Fire 1", "v_weapon_preset_fire_guns0", "Fire gun group 1 while held", w);
    Hold("Fire 2", "v_weapon_preset_fire_guns1", "Fire gun group 2 while held", w);
    Tap("Next guns", "v_weapon_preset_next", "Select the next gun group", w);
    Tap("Prev guns", "v_weapon_preset_prev", "Select the previous gun group", w);
    Tap("Gimbal", "v_weapon_gimbals_state_toggle", "Lock or unlock the gun gimbals", w);
    Tap("Aim mode", "v_weapon_aim_type_cycle", "Next aiming mode", w);
    Tap("Aim zoom", "v_ads_toggle", "Zoomed precision aiming on or off", "spaceship_view");
    Tap("EMP", "v_weapon_preset_emp", "Select the EMP (does not fire it)", w);

    group = "Missiles"; string mi = "spaceship_missiles";
    Tap("Launch", "v_weapon_toggle_launch_missile", "Launch missiles", mi);
    Tap("Next msl", "v_weapon_cycle_missile_fwd", "Next missile type", mi);
    Tap("Arm more", "v_weapon_increase_max_missiles", "Arm one more missile", mi);
    Tap("Arm less", "v_weapon_decrease_max_missiles", "Arm one missile fewer", mi);
    Tap("Bomb aim", "v_weapon_bombing_toggle_desired_impact_point", "Set or clear the bomb impact point", mi);

    group = "Countermeasures"; string d = "spaceship_defensive";
    Hold("Decoy", "v_weapon_countermeasure_decoy_launch", "Launch decoys (tap: one burst; hold: set the burst size, then launch)", d);
    Tap("Noise", "v_weapon_countermeasure_noise_launch", "Launch a noise cloud", d);
    Tap("Panic", "v_weapon_countermeasure_decoy_launch_panic", "Launch a large share of all decoys at once", d);

    group = "Shields";
    Tap("Sh front", "v_shield_raise_level_forward", "Strengthen the front shield", d);
    Tap("Sh back", "v_shield_raise_level_back", "Strengthen the back shield", d);
    Tap("Sh even", "v_shield_reset_level", "Spread the shields evenly again", d);

    group = "Targeting"; string t = "spaceship_targeting", ta = "spaceship_targeting_advanced";
    Tap("Target", "v_target_under_reticle", "Lock the target you are pointing at", ta);
    Tap("Hostile", "v_target_cycle_hostile_fwd", "Next hostile target", ta);
    Tap("Near foe", "v_target_cycle_hostile_reset", "Closest hostile target", ta);
    Tap("Attacker", "v_target_cycle_attacker_reset", "Closest target attacking you", ta);
    Tap("Friendly", "v_target_cycle_friendly_fwd", "Next friendly target", ta);
    Tap("In view", "v_target_cycle_in_view_fwd", "Next target in view", ta);
    Tap("Part", "v_target_cycle_subitem_fwd", "Next part of the target, such as an engine", ta);
    Tap("Whole", "v_target_cycle_subitem_reset", "Back to the whole target", ta);
    Tap("Unlock", "v_target_unlock", "Let go of the current target", t);
    Tap("Padlock", "v_look_ahead_start_target_tracking", "Keep your view on the target, on or off", t);

    group = "Scanning"; string s = "spaceship_scanning";
    Hold("Scan", "v_scanning_trigger_scan", "Scan the target while held", s);
    Hold("Ping", "v_invoke_ping", "Radar ping (hold to charge, let go to send)", "spaceship_radar");
    Tap("Scan wide", "v_inc_scan_focus_level", "Wider scan angle", s);
    Tap("Scan slim", "v_dec_scan_focus_level", "Narrower scan angle", s);

    group = "Mining"; string mn = "spaceship_mining";
    Tap("Laser", "v_toggle_mining_laser_fire", "Mining laser on or off", mn);
    Tap("Laser sel", "v_toggle_mining_laser_type", "Switch to the other mining laser", mn);
    Tap("Laser +", "v_increase_mining_throttle", "More mining laser power", mn);
    Tap("Laser -", "v_decrease_mining_throttle", "Less mining laser power", mn);
    Tap("Module 1", "v_mining_use_consumable1", "Use mining module 1", mn);
    Tap("Module 2", "v_mining_use_consumable2", "Use mining module 2", mn);

    group = "Salvage"; string sa = "spaceship_salvage";
    Tap("Salvage", "v_salvage_toggle_fire_focused", "Selected salvage beam on or off", sa);
    Tap("Fracture", "v_salvage_toggle_fire_fracture", "Fracture beam on or off", sa);
    Tap("Disinteg", "v_salvage_toggle_fire_disintegrate", "Disintegration beam on or off", sa);
    Tap("Beam wide", "v_salvage_increase_beam_spacing", "Move the salvage beams apart", sa);
    Tap("Beam slim", "v_salvage_decrease_beam_spacing", "Move the salvage beams together", sa);

    group = "Power"; string p = "spaceship_power";
    Tap("Ready", "v_flightready", "Get the ship ready to fly", "spaceship_general");
    Tap("Power", "v_power_toggle", "All power on or off", p);
    Tap("Shields", "v_power_toggle_shields", "Shield power on or off", p);
    Tap("Weapons", "v_power_toggle_weapons", "Weapon power on or off", p);
    Tap("Weap +", "v_engineering_assignment_weapons_increase", "More power to weapons (tap)", p);
    Tap("Weap -", "v_engineering_assignment_weapons_decrease", "Less power to weapons (tap)", p);
    Hold("Weap max", "v_engineering_assignment_weapons_max", "Full power to weapons (hold; a quick tap does nothing)", p);
    Hold("Weap min", "v_engineering_assignment_weapons_min", "Lowest power to weapons (hold; a quick tap does nothing)", p);
    Tap("Eng +", "v_engineering_assignment_engine_increase", "More power to engines (tap)", p);
    Tap("Eng -", "v_engineering_assignment_engine_decrease", "Less power to engines (tap)", p);
    Hold("Eng max", "v_engineering_assignment_engine_max", "Full power to engines (hold; a quick tap does nothing)", p);
    Hold("Eng min", "v_engineering_assignment_engine_min", "Lowest power to engines (hold; a quick tap does nothing)", p);
    Tap("Shld +", "v_engineering_assignment_shields_increase", "More power to shields (tap)", p);
    Tap("Shld -", "v_engineering_assignment_shields_decrease", "Less power to shields (tap)", p);
    Hold("Shld max", "v_engineering_assignment_shields_max", "Full power to shields (hold; a quick tap does nothing)", p);
    Hold("Shld min", "v_engineering_assignment_shields_min", "Lowest power to shields (hold; a quick tap does nothing)", p);
    Tap("Reset", "v_engineering_assignment_reset", "Reset the power split", p);

    group = "Landing and doors";
    Tap("ATC", "v_atc_request", "Ask to land or take off, or to enter a jump point", m); With("v_toggle_jump_request");
    Tap("Gear", "v_toggle_landing_system", "Landing gear up or down", m);
    Tap("Gear down", "v_deploy_landing_system", "Landing gear down", m);
    Tap("Gear up", "v_retract_landing_system", "Landing gear up", m);
    Hold("Autoland", "v_autoland", "Land automatically (hold; a quick tap does nothing)", m);
    Tap("Dock", "v_toggle_docking_request", "Ask to dock", "spaceship_docking");
    Tap("Doors", "v_toggle_all_doors", "Open or close all doors", seat);
    Tap("Door lock", "v_toggle_all_doorlocks", "Lock or unlock all doors", seat);
    Tap("Eject", "v_eject", "Eject from the ship (at once, on a single press)", seat);

    group = "Comms and map";
    Tap("Hail", "v_target_hail", "Call the target", "spaceship_target_hailing");
    Tap("Accept", "notification_accept", "Accept the message on screen", "default");
    Tap("Decline", "notification_decline", "Decline the message on screen", "default");
    Tap("mobiGlas", "mobiglas", "Open or close the mobiGlas", "spaceship_hud", "vehicle_general");
    Tap("Map", "v_starmap", "Open the star map", "spaceship_hud", "vehicle_general");

    // The game deletes binds for its saved views (view_director_mode) when it saves the file, so they are not offered
    group = "Camera"; string v = "spaceship_view", g = "vehicle_general";
    Tap("In / out", "v_view_cycle_fwd", "Next camera view (inside or outside)", v, g);
    Hold("Free look", "v_view_freelook_mode", "Look around freely while held", v, g);
    Hold("Behind", "v_view_look_behind", "Look behind while held", seat);

    group = "Lights";
    Tap("Lights", "v_lights", "Headlights on or off", "lights_controller");
    Tap("Night vis", "v_light_amplification_toggle", "Night vision on or off", seat);

    group = "Ground vehicles"; string gd = "vehicle_driver";
    Hold("Car boost", "v_boost", "Boost a ground vehicle while held", gd);
    Hold("Car brake", "v_brake", "Brake a ground vehicle while held", gd);
    Hold("Horn", "v_horn", "Sound the horn while held", g);
  }
}
