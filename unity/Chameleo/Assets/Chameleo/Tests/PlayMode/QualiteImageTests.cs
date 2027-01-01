using NUnit.Framework;

namespace Chameleo.Tests
{
    /// <summary>Qualité de l'image dans le navigateur : belle par défaut, baisse seulement si l'ordinateur peine, et seulement si cela aide.</summary>
    public class QualiteImageTests
    {
        static void Feed(QualiteImage.Juge j, params float[] fps) { foreach (var f in fps) j.Mesure(f); }

        [Test]
        public void Un_ordinateur_a_l_aise_garde_la_belle_image()
        {
            var j = new QualiteImage.Juge();
            Feed(j, 60f, 60f, 40f, 60f, 45f, 60f, 60f);                       // un creux isolé ne compte pas
            Assert.AreEqual(QualiteImage.Cran.Belle, j.Cran);
        }

        [Test]
        public void Un_ordinateur_qui_peine_descend_cran_par_cran()
        {
            var j = new QualiteImage.Juge();
            Feed(j, 25f, 25f);
            Assert.AreEqual(QualiteImage.Cran.Equilibree, j.Cran);
            Feed(j, 35f, 35f);
            Assert.AreEqual(QualiteImage.Cran.Legere, j.Cran);
            Feed(j, 55f, 30f, 30f, 30f);
            Assert.AreEqual(QualiteImage.Cran.Legere, j.Cran, "pas plus bas que l'image légère");
        }

        [Test]
        public void Si_baisser_n_aide_pas_l_image_redevient_belle_et_n_y_touche_plus()
        {
            var j = new QualiteImage.Juge();
            Feed(j, 30f, 30f, 31f);                                           // le processeur est en cause, pas la carte graphique
            Assert.AreEqual(QualiteImage.Cran.Belle, j.Cran);
            Assert.IsTrue(j.Fixe);
            Feed(j, 20f, 20f, 20f, 20f);
            Assert.AreEqual(QualiteImage.Cran.Belle, j.Cran);
        }
    }
}
