// Règles du mode Chameleo AR : toutes les valeurs d'équilibrage sont ici, et nulle part ailleurs.
// Le serveur envoie cette table aux téléphones : le jeu affiche toujours les valeurs réellement appliquées.
// Unités : mètres, secondes, points de vie.

export const TICK = 30;                    // simulation (Hz)
export const SNAPSHOT_EVERY = 2;           // un état envoyé tous les 2 pas (15 Hz), interpolé par les téléphones
export const MAX_PLAYERS = 8;

export const COMMON = {
  hp: 100,
  bodyRadius: 0.38,                        // volume touché : capsule du sol au téléphone, plus large que l'erreur de recalage
  invulnerable: 1.5,                       // après une réapparition
  respawn: 3,
};

/** Langue : la portée (6 m) est celle de l'aventure ; la vitesse est réduite pour que le bouclier se lève à temps. */
export const TONGUE = {
  range: 6, speed: 14, radius: 0.09, damage: 20, cooldown: 1.0,
  // appui prolongé : la langue-grappin arrache un bouclier et entrave la cible
  charge: 0.6, grabDamage: 12, grabCooldown: 2.4, grabSpeed: 10,
  entangle: 1.6,                           // s : la cible entravée ne peut ni bouclier, ni pouvoir, ni camouflage
  slow: 1.2, slowFactor: 0.5,              // coup simple : les recharges de la cible tournent à mi-vitesse
};

export const SHIELD = { duration: 1.6, cooldown: 5, hits: 2 };

/** Contre : bouclier levé juste avant l'impact. Récompense la lecture de l'adversaire, pas le bouclier levé d'avance. */
export const PARRY = { window: 0.3, penalty: 2.2 };          // s ; langue de l'attaquant rechargée au plus tôt après penalty

/** Attaque surprise : langue tirée en étant camouflé. Le camouflage devient une ouverture, pas seulement une fuite. */
export const AMBUSH = { bonus: 12 };

/**
 * Luciole : objectif commun qui se pose tour à tour en un point équitable de l'arène. On l'attrape avec la langue, à distance :
 * se replacer paie, et personne ne se presse au même endroit (une zone à occuper rapprocherait les joueurs téléphone en main).
 */
export const FIREFLY = { first: 8, every: 14, life: 12, radius: 0.24, heal: 15, power: 0.5, score: 1, drift: 0.18, clear: 0.35 };

/** Combos d'équipe : il faut toujours deux pouvoirs, donc deux joueurs. */
export const COMBO = {
  revealed: 8,                             // Prisme d'un coéquipier + ma langue sur la cible révélée
  own: 6,                                  // seule, Caléane profite aussi de son Prisme, un peu moins qu'un équipier guidé par elle
  thorns: 1.1,                             // s : mur végétal dans une onde alliée = ronces, la langue qui s'y plante entrave son propriétaire
};

/** Vision commune : position approximative, figée à l'instant du scan. Le Prisme de Caléane est la version forte. */
export const SCAN = { range: 8, duration: 2.2, cooldown: 14, blur: 0.4 };

/** Camouflage commun de l'aventure, à la place d'une esquive physique (personne ne doit bondir téléphone en main). */
export const CAMO = { duration: 2.5, cooldown: 12 };

export const POWERS = {
  caleo:   { type: "dome",   name: "Dôme protecteur", range: 2.2, duration: 4, cooldown: 18, hits: 3 },
  calea:   { type: "slow",   name: "Onde de lenteur", range: 1.6, duration: 5, cooldown: 13, reach: 5, factor: 0.45 },
  caleon:  { type: "plant",  name: "Mur végétal",     range: 0.7, duration: 9, cooldown: 11, reach: 4, height: 1.5, hits: 3 },
  caleane: { type: "reveal", name: "Prisme",          range: 10,  duration: 4, cooldown: 14 },
};

/** Sécurité physique : ces règles rendent la course et le corps à corps inutiles. */
export const SAFETY = {
  maxSpeed: 2.2, speedHold: 0.35,          // plus vite que ça pendant ce temps : attaques coupées, « Ralentis »
  minDistance: 1.0,                        // deux joueurs plus proches que ça ne peuvent pas s'attaquer
  zoneMargin: 0.3,                         // hors de la zone (plus cette marge) : attaques coupées
  poseTimeout: 0.8,                        // sans position depuis ce temps : suivi perdu
  lostMax: 30,                             // pause maximale pour un joueur perdu
  reconnect: 45,                           // place gardée après une coupure
};

/** Un nouveau mode = une ligne ici. teams : 0 = chacun pour soi. */
export const MODES = {
  duel:     { label: "Duel",             teams: 2, perTeam: 1, respawn: false, rounds: 2, time: 90,  score: 0 },
  equipe:   { label: "Équipes",          teams: 2, perTeam: 4, respawn: true,  rounds: 1, time: 240, score: 15 },
  melee:    { label: "Chacun pour soi",  teams: 0, perTeam: 8, respawn: true,  rounds: 1, time: 240, score: 10 },
  survie:   { label: "Dernier survivant", teams: 0, perTeam: 8, respawn: false, rounds: 2, time: 150, score: 0 },
  creatif:  { label: "Créatif",          teams: 2, perTeam: 4, respawn: true,  rounds: 1, time: 180, score: 10, custom: true },
};

/** Bornes du mode créatif : le serveur refuse tout ce qui en sort. */
export const LIMITS = {
  hp: [20, 300], time: [30, 600], rounds: [1, 5], score: [0, 50], cooldown: [0.25, 3], respawnDelay: [1, 10],
};
export const DEFAULT_OPTIONS = { hp: 100, cooldown: 1, respawnDelay: 3, off: [], friendly: false };
export const ACTIONS = ["tongue", "grab", "shield", "scan", "camo", "power"];

export const publicRules = () => ({ common: COMMON, tongue: TONGUE, shield: SHIELD, scan: SCAN, camo: CAMO, parry: PARRY, firefly: FIREFLY, powers: POWERS, safety: SAFETY });
