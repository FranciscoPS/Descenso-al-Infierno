using DescensoCartas3D.Combat;
using NUnit.Framework;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>La regla del clic afuera de las ventanas (DAI-41, AC-4 y AC-5).</summary>
    public class ModalDismissTests
    {
        [Test]
        public void StartsInsideEndsOutside_DoesNotDismiss()
        {
            Assert.That(ModalDismiss.ShouldDismiss(startedOutside: false, endedOutside: true, mandatory: false), Is.False);
        }

        [Test]
        public void StartsOutsideEndsInside_DoesNotDismiss()
        {
            Assert.That(ModalDismiss.ShouldDismiss(startedOutside: true, endedOutside: false, mandatory: false), Is.False);
        }

        [Test]
        public void StartsAndEndsOutside_Dismisses()
        {
            Assert.That(ModalDismiss.ShouldDismiss(startedOutside: true, endedOutside: true, mandatory: false), Is.True);
        }

        [Test]
        public void StartsAndEndsInside_DoesNotDismiss()
        {
            Assert.That(ModalDismiss.ShouldDismiss(startedOutside: false, endedOutside: false, mandatory: false), Is.False);
        }

        [Test]
        public void MandatoryWindow_NeverDismissesByClickOutside()
        {
            Assert.That(ModalDismiss.ShouldDismiss(startedOutside: true, endedOutside: true, mandatory: true), Is.False);
        }
    }
}
