using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Retours de coopération (décembre 2026), ajouté par le HUD dans chaque map : traduit les événements de jeu en messages courts et
    /// vibrations sur le téléphone du joueur concerné (pouvoir activé ou qui touche, langue accrochée, sauvetage, bouclier, poussée de
    /// Caléo, chute, danger proche, camarade en difficulté, camouflage presque vide, palier réussi, joueur éloigné du groupe),
    /// et ajoute les effets visibles à la télévision (bouclier qui absorbe).
    /// </summary>
    public class CoopFeedback : MonoBehaviour
    {
        const PhoneFeedback.Strength L = PhoneFeedback.Strength.Light, M = PhoneFeedback.Strength.Medium, S = PhoneFeedback.Strength.Strong;
        readonly HashSet<ChameleonCharacter> hooked = new HashSet<ChameleonCharacter>();
        readonly Dictionary<ChameleonCharacter, float> nextDanger = new Dictionary<ChameleonCharacter, float>(), nextFar = new Dictionary<ChameleonCharacter, float>();
        float next;

        void OnEnable()
        {
            GameEvents.PowerUsed += OnPower;
            GameEvents.PowerHit += OnPowerHit;
            GameEvents.ShieldAbsorbed += OnShield;
            GameEvents.CharacterRescued += OnRescued;
            GameEvents.CharacterFell += OnFell;
            GameEvents.CharacterDetected += OnDetected;
            GameEvents.NeedsHelp += OnNeedsHelp;
            GameEvents.AllyPushed += OnPushed;
            GameEvents.CamouflageLow += OnCamoLow;
            GameEvents.CamouflageExhausted += OnCamoEmpty;
            GameEvents.PalierCompleted += OnPalier;
            ColorShard.Collected += OnShard;
        }

        void OnDisable()
        {
            GameEvents.PowerUsed -= OnPower;
            GameEvents.PowerHit -= OnPowerHit;
            GameEvents.ShieldAbsorbed -= OnShield;
            GameEvents.CharacterRescued -= OnRescued;
            GameEvents.CharacterFell -= OnFell;
            GameEvents.CharacterDetected -= OnDetected;
            GameEvents.NeedsHelp -= OnNeedsHelp;
            GameEvents.AllyPushed -= OnPushed;
            GameEvents.CamouflageLow -= OnCamoLow;
            GameEvents.CamouflageExhausted -= OnCamoEmpty;
            GameEvents.PalierCompleted -= OnPalier;
            ColorShard.Collected -= OnShard;
        }

        static void Send(ChameleonCharacter c, PhoneFeedback.Strength s, string text, string kind, bool urgent = false) => PhoneFeedback.Send(c, s, text, kind, urgent);

        void OnPower(ChameleonCharacter c, PowerType p)
        {
            string text = p == PowerType.Force ? "Force de Caléo !" : p == PowerType.Anticipation ? "Vigilance activée !"
                        : p == PowerType.Bouclier ? "Bouclier activé !" : "Révélation !";
            Send(c, M, text, PhoneFeedback.Ok);
        }

        void OnPowerHit(ChameleonCharacter c, PowerType p, int n)
        {
            if (p == PowerType.Anticipation)
                Send(c, n > 0 ? M : L, n > 0 ? (n == 1 ? "1 danger repéré !" : $"{n} dangers repérés !") : "Aucun danger en vue", n > 0 ? PhoneFeedback.Danger : PhoneFeedback.Info, true);
            else if (p == PowerType.Revelation) Send(c, M, "Une piste brille !", PhoneFeedback.Ok, true);
            else if (p == PowerType.Force) Send(c, S, "Caléo utilise sa force !", PhoneFeedback.Ok, true);
        }

        void OnShield(ChameleonCharacter target, ChameleonCharacter guardian)
        {
            if (target)
            {
                FxFactory.Burst(FxKind.ShieldPop, target.Center, guardian ? guardian.Definition.color : Color.green, 1.3f);
                FxFactory.Pulse(target.Feet + Vector3.up * 0.05f, 2.6f, guardian ? guardian.Definition.color : Color.green);
                GroupCamera.Shake(0.08f, 0.2f);
            }
            if (guardian && target && guardian != target) Send(guardian, S, $"Ton bouclier a protégé {target.DisplayName} !", PhoneFeedback.Ok, true);
            if (target) Send(target, S, guardian && guardian != target ? "Le bouclier de Caléon t'a protégé !" : "Bouclier : coup absorbé !", PhoneFeedback.Ok, true);
        }

        void OnRescued(ChameleonCharacter saved, ChameleonCharacter rescuer)
        {
            if (!saved || !rescuer || rescuer == saved) return;
            Send(saved, S, $"{rescuer.DisplayName} t'a sauvé !", PhoneFeedback.Ok, true);
            Send(rescuer, M, $"Tu as sauvé {saved.DisplayName} !", PhoneFeedback.Ok, true);
        }

        void OnFell(ChameleonCharacter c) => Send(c, S, "Aïe ! Retour au dernier point de contrôle", PhoneFeedback.Danger, true);
        void OnDetected(ChameleonCharacter c) => Send(c, S, "Repéré ! Cache-toi vite", PhoneFeedback.Danger, true);

        void OnNeedsHelp(ChameleonCharacter c)
        {
            if (!c) return;
            Send(c, M, "Tes amis peuvent te tirer avec leur langue !", PhoneFeedback.Help, true);
            foreach (var other in ChameleonCharacter.All)
            {
                if (!other || other == c || !other.IsHuman) continue;
                Vector3 d = other.Feet - c.Feet;
                d.y = 0f;
                if (d.magnitude < 14f) Send(other, M, $"{c.DisplayName} a besoin d'aide ! Accroche-le avec ta langue !", PhoneFeedback.Help);
            }
        }

        void OnPushed(ChameleonCharacter ally, ChameleonCharacter by)
        {
            if (!ally || !by) return;
            Send(by, M, $"Tu as poussé {ally.DisplayName} !", PhoneFeedback.Ok, true);
            Send(ally, M, "Caléo t'a donné un coup de pouce !", PhoneFeedback.Ok, true);
            DialogueDirector.Request(ally, DialogueMoment.Thanks, by.DisplayName);
        }

        void OnCamoLow(ChameleonCharacter c) => Send(c, L, "Camouflage presque épuisé", PhoneFeedback.Alert);
        void OnCamoEmpty(ChameleonCharacter c) => Send(c, M, "Camouflage épuisé : il se recharge", PhoneFeedback.Alert, true);

        void OnPalier(int index, string title)
        {
            foreach (var c in ChameleonCharacter.All) Send(c, M, "Palier réussi, bravo l'équipe !", PhoneFeedback.Ok, true);
        }

        /// <summary>Éclat de couleur trouvé : annonce sur la télévision (seul écran du jeu) et vibration pour toute l'équipe.</summary>
        void OnShard(ColorShard shard, int found)
        {
            NotificationCenter.Post(NoticeKind.Success, $"Éclat de couleur {found}/{ColorShard.PerMap}", new Color(0.8f, 0.55f, 1f), "eclat", 1f);
            foreach (var c in ChameleonCharacter.All) Send(c, M, "Éclat de couleur", PhoneFeedback.Ok, true);
        }

        void Update()
        {
            if (Time.time < next) return;
            next = Time.time + 0.5f;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || !c.IsHuman) continue;
                if (hooked.Add(c) && c.Tongue) c.Tongue.Attached += _ => PhoneFeedback.Send(c, L, "", PhoneFeedback.Info);   // langue accrochée : petite vibration
                if (!nextDanger.TryGetValue(c, out float nd) || Time.time >= nd)
                    foreach (var d in Registry<IDanger>.All)
                    {
                        if (d == null || !d.IsDangerActive || !d.Threatens(c.Feet, 1.5f)) continue;
                        Send(c, S, "Danger à proximité !", PhoneFeedback.Danger);
                        nextDanger[c] = Time.time + 8f;
                        break;
                    }
                var cam = GroupCamera.Main;
                if (cam && cam.FarFor(c) > GameplayTuning.StragglerNotice && (!nextFar.TryGetValue(c, out float nf) || Time.time >= nf))
                {
                    Send(c, L, GameText.FarFromGroup, PhoneFeedback.Info);
                    nextFar[c] = Time.time + 12f;
                }
            }
        }
    }
}
