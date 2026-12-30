using System.Collections;
using TMPro;
using UnityEngine;

namespace VervePlace.YandexGames.Samples
{
    public class AuthorizationGroup : MonoBehaviour
    {
        [SerializeField] private TMP_Text _authorizationStatusText;
        
        private void Awake()
        {
            PlayerAccount.Authorized += OnAuthorized;
            PlayerAccount.ProgressChanged += OnAuthorized;
            PlayerAccount.ProgressRefreshFailed += OnRefreshError;
            PlayerAccount.AuthorizationDialogOpened += OnAuthorizationDialogOpened;
            PlayerAccount.AuthorizationDialogClosed += OnAuthorizationDialogClosed;
        }

        private IEnumerator Start()
        {
            yield return new WaitUntil(() => YandexGamesSDK.IsInitialized || YandexGamesSDK.State == InitializationState.Failed);
            OnAuthorized();
        }

        private void OnDestroy()
        {
            PlayerAccount.Authorized -= OnAuthorized;
            PlayerAccount.ProgressChanged -= OnAuthorized;
            PlayerAccount.ProgressRefreshFailed -= OnRefreshError;
            PlayerAccount.AuthorizationDialogOpened -= OnAuthorizationDialogOpened;
            PlayerAccount.AuthorizationDialogClosed -= OnAuthorizationDialogClosed;
        }

        private bool _retry;

        private void OnRefreshError(string message)
        {
            _retry = true;
            _authorizationStatusText.text = message + " Press Authorize to retry.";
        }

        public void OnAuthorizeButtonClicked()
        {
            if (_retry)
            {
                _retry = false;
                PlayerAccount.RefreshProgress();
            }
            else PlayerAccount.Authorize(OnAuthorized, message => _authorizationStatusText.text = message);
        }

        private void OnAuthorized() =>
            _authorizationStatusText.text = PlayerAccount.IsAuthorized
                ? "<color=\"green\">Authorized"
                : "<color=\"red\">Not authorized";

        private void OnAuthorizationDialogOpened() => 
            _authorizationStatusText.text = "<color=\"orange\">Authorization dialog opened";

        private void OnAuthorizationDialogClosed() => 
            _authorizationStatusText.text = "<color=\"orange\">Authorization dialog closed";
    }
}
