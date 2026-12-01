using System.Collections.Generic;
using System.Linq;
using Chameleo.Level02;
using Chameleo.Level03;
using UnityEngine;
using static Chameleo.Trailer.Cam;

namespace Chameleo.Trailer
{
    /// <summary>Liste des plans de la bande-annonce (storyboard : Trailer/STORYBOARD.md). Tout est joué dans les vraies scènes :
    /// les bots jouent les paliers, les pouvoirs sont déclenchés par de vraies commandes.</summary>
    public static class TrailerShots
    {
        const string Studio = "Tournage_Studio", Map1 = "Tournage_Niveau01", Map2 = "Niveau02_ChutesEmeraude", Map3 = "Niveau03_GrottesCristal", Map4 = "Tournage_Niveau04";
        static Vector3 Stage(int i) => TrailerStudio.Stages[i];
        static bool Near(ChameleonCharacter c, Vector3 p, float d) { var v = c.Feet - p; v.y = 0f; return v.magnitude < d; }
        static bool AnyNear(Vector3 p, float d) => ChameleonCharacter.All.Any(c => Near(c, p, d));

        public static IEnumerable<Shot> All
        {
            get
            {
                // ---------------------------------------------------------- présentation des quatre caméléons (plateau)
                yield return new Shot
                {
                    name = "s01_caleo_force", scene = Studio, duration = 4f, warmup = 0.5f,
                    setup = c => TrailerStudio.Place(CharacterId.Caleo, Stage(0), 90f),
                    onFrame = c => c.Script(CharacterId.Caleo).Power = c.PulseAt(1.3f),
                    camera = c => Dolly(c, Stage(0) + new Vector3(-0.9f, 1.05f, 3.7f), Stage(0) + new Vector3(0.1f, 0.85f, 2.5f), Stage(0) + new Vector3(0.7f, 0.75f, 0f), Stage(0) + new Vector3(0.8f, 0.7f, 0f), 34f),
                };
                yield return new Shot
                {
                    name = "s02_calea_anticipe", scene = Studio, duration = 4f, warmup = 0.5f,
                    setup = c => TrailerStudio.Place(CharacterId.Calea, Stage(1), 0f),
                    onFrame = c => c.Script(CharacterId.Calea).Power = c.PulseAt(1.1f),
                    camera = c => Dolly(c, Stage(1) + new Vector3(0.4f, 1.3f, 4.8f), Stage(1) + new Vector3(0f, 1.05f, 3.3f), Stage(1) + new Vector3(0f, 0.9f, -1f), Stage(1) + new Vector3(0f, 0.8f, -0.8f), 36f),
                };
                yield return new Shot
                {
                    name = "s03_caleon_bouclier", scene = Studio, duration = 4f, warmup = 0.5f,
                    setup = c => TrailerStudio.Place(CharacterId.Caleon, Stage(2), 0f),
                    onFrame = c => c.Script(CharacterId.Caleon).Power = c.PulseAt(1.1f),
                    camera = c => Orbit(c, Stage(2), 3.3f, 0.75f, -28f, 18f, 34f, 0.55f),
                };
                yield return new Shot
                {
                    name = "s04_caleane_revele", scene = Studio, duration = 4f, warmup = 0.5f,
                    setup = c => TrailerStudio.Place(CharacterId.Caleane, Stage(3), 20f),
                    onFrame = c => c.Script(CharacterId.Caleane).Power = c.PulseAt(1.1f),
                    camera = c => Dolly(c, Stage(3) + new Vector3(-1.4f, 1.1f, 3.8f), Stage(3) + new Vector3(-0.2f, 1.0f, 3.1f), Stage(3) + new Vector3(0.7f, 0.8f, -0.6f), Stage(3) + new Vector3(0.8f, 0.8f, -0.7f), 36f),
                };
                yield return new Shot
                {
                    name = "s05_famille", scene = Studio, duration = 5f, warmup = 0.3f,
                    setup = c => TrailerStudio.LineUp(Vector3.zero, 1.45f),
                    onFrame = c => { if (c.PulseAt(0.2f)) foreach (var ch in ChameleonCharacter.All) ch.Visual.PlayVictory(6f); },
                    camera = c => Dolly(c, new Vector3(0f, 0.75f, 2.4f), new Vector3(0f, 1.5f, 6.2f), new Vector3(0f, 0.65f, 0f), new Vector3(0f, 0.6f, 0f), 42f),
                };

                // ---------------------------------------------------------- map 1 : la grande forêt (exploration)
                yield return new Shot
                {
                    name = "m1_vue", scene = Map1, duration = 4.5f, warmup = 1f,
                    camera = c => Dolly(c, new Vector3(-28f, 24f, -34f), new Vector3(30f, 27f, -38f), new Vector3(-2f, 0f, 0f), new Vector3(50f, 0f, 4f), 46f),
                };
                yield return new Shot
                {
                    name = "m1_exploration", scene = Map1, duration = 5f, warmup = 0.6f,
                    camera = c => Follow(c, c.Center, new Vector3(-4.8f, 2.4f, -4.2f), new Vector3(2.2f, 0.2f, 0.6f), 42f),
                };

                // ---------------------------------------------------------- map 2 : les chutes d'émeraude
                yield return new Shot
                {
                    name = "m2_vue", scene = Map2, duration = 5f, warmup = 1f,
                    camera = c => Dolly(c, new Vector3(44f, 42f, -22f), new Vector3(40f, 48f, 58f), new Vector3(0f, 2f, 40f), new Vector3(4f, 8f, 140f), 46f),
                };
                yield return new Shot
                {
                    name = "m2_nenuphar_sauvetage", scene = Map2, zone = 0, duration = 6.5f, warmup = 0.6f,
                    setup = c =>
                    {
                        var pad = c.Zone<Palier1Nenuphars>().pads[1].transform.position;
                        c.Get(CharacterId.Calea).Teleport(pad + Vector3.up * 0.4f, Quaternion.identity);
                        foreach (var id in new[] { CharacterId.Caleo, CharacterId.Caleon, CharacterId.Caleane })
                            c.Get(id).Teleport(new Vector3(pad.x + ((int)id - 1.5f) * 1.2f, 0.1f, pad.z - 3.6f), Quaternion.identity);
                    },
                    camera = c =>
                    {
                        var pad = c.Zone<Palier1Nenuphars>().pads[1].transform.position;
                        return Dolly(c, pad + new Vector3(-4.2f, 3.4f, -6.5f), pad + new Vector3(-2.2f, 2.6f, -5.2f), pad + new Vector3(1f, 0f, 0f), pad + new Vector3(2f, 0f, -0.6f), 40f);
                    },
                };
                yield return new Shot
                {
                    name = "m2_rondins_caleo", scene = Map2, zone = 1, duration = 5f, warmup = 30f,
                    startWhen = c => Near(c.Get(CharacterId.Caleo), c.Zone<Palier2Rondins>().logs[0].transform.position, 2.4f),
                    camera = c =>
                    {
                        var log = c.Zone<Palier2Rondins>().waitPoint.position;
                        return Dolly(c, log + new Vector3(3.6f, 1.4f, 5.8f), log + new Vector3(2.4f, 1.6f, 7.4f), log + new Vector3(0f, 0.7f, 1.2f), log + new Vector3(0f, 0.6f, 2.4f), 40f);
                    },
                };
                yield return new Shot
                {
                    name = "m2_langues", scene = Map2, zone = 2, duration = 6f, warmup = 30f,
                    startWhen = c => AnyNear(c.Zone<Palier3Langues>().takeoff.position, 1.6f),
                    camera = c =>
                    {
                        var z = c.Zone<Palier3Langues>();
                        var mid = (z.takeoff.position + z.landing.position) * 0.5f;
                        return Dolly(c, mid + new Vector3(-1.5f, 2.6f, -9.5f), mid + new Vector3(1.5f, 2.2f, -8.6f), mid + new Vector3(-1f, 2f, 0f), mid + new Vector3(1f, 1.6f, 0f), 44f);
                    },
                };
                yield return new Shot
                {
                    name = "m2_serpent_repere", scene = Map2, zone = 3, duration = 4.5f, warmup = 0.4f,
                    setup = c =>
                    {
                        var s = c.Zone<Palier4Serpents>().snakes[0].transform;
                        c.Get(CharacterId.Calea).Teleport(s.position + s.forward * 3.4f - s.right * 2.6f + Vector3.up * 0.1f, Quaternion.LookRotation(s.right));
                        c.Script(CharacterId.Calea);
                    },
                    onFrame = c => c.Script(CharacterId.Calea).Move = c.t < 2.2f ? new Vector2(0.45f, 0f) : Vector2.zero,
                    camera = c =>
                    {
                        var s = c.Zone<Palier4Serpents>().snakes[0].transform;
                        return Dolly(c, s.position - s.forward * 4.6f + s.right * 2.6f + Vector3.up * 2.6f, s.position - s.forward * 4.0f + s.right * 2.2f + Vector3.up * 2.3f,
                                     s.position + s.forward * 2.6f + Vector3.up * 0.4f, s.position + s.forward * 2.4f + Vector3.up * 0.4f, 44f);
                    },
                };
                yield return new Shot
                {
                    name = "m2_serpent_camouflage", scene = Map2, zone = 3, duration = 6f, warmup = 25f,
                    startWhen = c => ChameleonCharacter.All.Any(ch => ch.IsCamouflaged && Near(ch, c.Zone<Palier4Serpents>().snakes[0].transform.position, 7f)),
                    camera = c =>
                    {
                        var s = c.Zone<Palier4Serpents>().snakes[0].transform;
                        var look = Vector3.Lerp(s.position + s.forward * 2.5f, c.Center, 0.5f);
                        return new CamPose(c.Smooth("serpent", s.position - s.forward * 1.6f + s.right * 3.2f + Vector3.up * 2.4f, 2f), c.Smooth("visee", look, 2f), 44f);
                    },
                };
                yield return new Shot
                {
                    name = "m2_tyrolienne", scene = Map2, zone = 4, duration = 6f, warmup = 40f,
                    startWhen = c => c.Zone<Palier5Tyrolienne>().GetComponent<ZiplineStation>().plate.IsPressed,
                    camera = c => Dolly(c, new Vector3(-6.5f, 9.6f, 117.5f), new Vector3(-4.5f, 9.2f, 118.2f), new Vector3(-6f, 7.4f, 124.2f), new Vector3(-3.5f, 7.4f, 124.8f), 42f),
                };
                yield return new Shot
                {
                    name = "m2_poissons", scene = Map2, zone = 6, duration = 6f, warmup = 6f,
                    camera = c => Follow(c, c.Center, new Vector3(6.5f, 4.6f, -5.5f), new Vector3(0f, 0.3f, 1.5f), 44f),
                };
                yield return new Shot
                {
                    name = "m2_arc_en_ciel", scene = Map2, zone = 7, duration = 9f, warmup = 40f,
                    startWhen = c => c.Zone<RainbowFinale>().FinaleStarted,
                    camera = c =>
                    {
                        var s = c.Zone<RainbowFinale>().source.position;
                        return Dolly(c, s + new Vector3(0.5f, 1.6f, -7.5f), s + new Vector3(0f, 6.5f, -17f), s + new Vector3(0f, 1.4f, 0f), s + new Vector3(0f, 7.5f, 10f), 46f);
                    },
                };

                // ---------------------------------------------------------- map 3 : les grottes de cristal
                yield return new Shot
                {
                    name = "m3_vue", scene = Map3, duration = 4.5f, warmup = 1f,
                    camera = c => Dolly(c, new Vector3(16f, 26f, 6f), new Vector3(12f, 22f, 66f), new Vector3(0f, 0f, 36f), new Vector3(0f, 0f, 104f), 46f),
                };
                yield return new Shot
                {
                    name = "m3_pont_cristal", scene = Map3, zone = 0, duration = 6f, warmup = 30f,
                    startWhen = c => AnyNear(c.Zone<Palier1PontCristal>().nearPlate.transform.position, 2.6f),
                    camera = c => Dolly(c, new Vector3(7.5f, 4.6f, 7.5f), new Vector3(5.5f, 4.2f, 9.5f), new Vector3(-1f, 0f, 16f), new Vector3(0f, 0f, 20f), 44f),
                };
                yield return new Shot
                {
                    name = "m3_cristal_brise", scene = Map3, zone = 1, duration = 4.5f, warmup = 30f,
                    startWhen = c => Near(c.Get(CharacterId.Caleo), c.Zone<Palier2CristalBloquant>().caleoStand.position, 2.2f),
                    camera = c => Dolly(c, new Vector3(1.6f, 1.4f, 53.8f), new Vector3(1.2f, 1.3f, 52.6f), new Vector3(0f, 1.1f, 48f), new Vector3(0f, 0.9f, 47.6f), 42f),
                };
                yield return new Shot
                {
                    name = "m3_balancier", scene = Map3, zone = 2, duration = 6f, warmup = 30f,
                    startWhen = c => AnyNear(c.Zone<CrossingCourse>().crossings[0].takeoff.position, 1.5f),
                    camera = c => Dolly(c, new Vector3(7.5f, 4.2f, 66f), new Vector3(7f, 4.6f, 72f), new Vector3(0f, 2.5f, 66.5f), new Vector3(0f, 2.5f, 73f), 46f),
                };
                yield return new Shot
                {
                    name = "m3_chose_du_noir", scene = Map3, zone = 4, duration = 6f, warmup = 30f,
                    startWhen = c => { var p = c.Zone<ShelterCrossing>().predator; return p.TimeToDive < 2.6f && p.TimeToDive > 2.2f; },
                    camera = c => Dolly(c, new Vector3(-6f, 8.5f, 139f), new Vector3(-4f, 7.5f, 143f), new Vector3(0f, 0f, 152f), new Vector3(0f, 0.5f, 156f), 46f),
                };
                yield return new Shot
                {
                    name = "m3_pont_de_pierre", scene = Map3, zone = 5, duration = 5.5f, warmup = 30f,
                    startWhen = c => Near(c.Get(CharacterId.Caleo), c.Zone<Palier6PontPierre>().caleoStand.position, 2.4f),
                    camera = c => Dolly(c, new Vector3(-7f, 5f, 188.5f), new Vector3(-6.5f, 4.2f, 190.5f), new Vector3(2f, -2f, 201f), new Vector3(1f, 0f, 202f), 46f),
                };
                yield return new Shot
                {
                    name = "m3_fusion", scene = Map3, zone = 6, duration = 8f, warmup = 40f,
                    startWhen = c => c.Zone<RainbowFinale>().FinaleStarted,
                    camera = c => Orbit(c, c.Zone<RainbowFinale>().source.position, 8.5f, 4.5f, 200f, 150f, 46f, 1.5f),
                };

                // ---------------------------------------------------------- map 4 : la canopée (exploration)
                yield return new Shot
                {
                    name = "m4_vue", scene = Map4, duration = 4.5f, warmup = 1f,
                    camera = c => Dolly(c, new Vector3(26f, 58f, -34f), new Vector3(-18f, 54f, 16f), new Vector3(0f, 31f, 8f), new Vector3(2f, 36f, 72f), 46f),
                };
                yield return new Shot
                {
                    name = "m4_exploration", scene = Map4, duration = 5f, warmup = 0.6f,
                    camera = c => Follow(c, c.Center, new Vector3(4.6f, 2.6f, -5f), new Vector3(-0.6f, 0.3f, 2.5f), 42f),
                };

                // ---------------------------------------------------------- vue du jeu pour la télévision (avec l'interface)
                yield return new Shot
                {
                    name = "tv_langues", scene = Map2, zone = 2, duration = 8f, warmup = 30f, gameView = true,
                    startWhen = c => AnyNear(c.Zone<Palier3Langues>().takeoff.position, 3f),
                };
                yield return new Shot
                {
                    name = "tv_serpents", scene = Map2, zone = 3, duration = 8f, warmup = 1f, gameView = true,
                };
            }
        }
    }
}
