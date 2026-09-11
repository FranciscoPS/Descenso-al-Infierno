using System.Collections;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class VictoryScreenUI : MonoBehaviour
    {
        [SerializeField] private CombatController controller;
        [SerializeField] private GameObject victoryScreen;

        private CombatController _boundController;
        private Coroutine _showRoutine;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (controller == null) controller = FindAnyObjectByType<CombatController>();
        }

        private void OnEnable()
        {
            Bind();
            Refresh();
        }

        private void OnDisable()
        {
            Unbind();
            StopShowRoutine();
        }

        public void Configure(CombatController combatController)
        {
            Unbind();
            controller = combatController;
            if (isActiveAndEnabled)
            {
                Bind();
                Refresh();
            }
        }

        private void Bind()
        {
            if (_boundController == controller || controller == null) return;
            _boundController = controller;
            _boundController.ViewStateChanged += Refresh;
        }

        private void Unbind()
        {
            if (_boundController != null) _boundController.ViewStateChanged -= Refresh;
            _boundController = null;
        }

        private void Refresh()
        {
            if (victoryScreen == null) return;

            bool victorious = controller != null
                              && controller.Session != null
                              && controller.Session.Phase == CombatPhase.Victory;
            if (!victorious)
            {
                StopShowRoutine();
                SetScreenVisible(false);
                return;
            }

            if (controller.IsPresentationBusy)
            {
                SetScreenVisible(false);
                if (_showRoutine == null) _showRoutine = StartCoroutine(ShowAfterPresentation());
                return;
            }

            SetScreenVisible(true);
        }

        private IEnumerator ShowAfterPresentation()
        {
            while (controller != null && controller.IsPresentationBusy) yield return null;
            _showRoutine = null;
            Refresh();
        }

        private void StopShowRoutine()
        {
            if (_showRoutine == null) return;
            StopCoroutine(_showRoutine);
            _showRoutine = null;
        }

        private void SetScreenVisible(bool visible)
        {
            if (visible) controller?.HideItemUI();
            if (victoryScreen != null && victoryScreen.activeSelf != visible)
                victoryScreen.SetActive(visible);
        }
    }
}
