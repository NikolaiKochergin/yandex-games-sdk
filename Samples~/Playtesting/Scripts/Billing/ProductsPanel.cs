using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace VervePlace.YandexGames.Samples
{
    public class ProductsPanel : MonoBehaviour
    {
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _responseText;
        [SerializeField] private CatalogProductView _catalogProductPrefab;
        [SerializeField] private PurchasedProductView _purchasedProductPrefab;
        [SerializeField] private Transform _purchasesContainer;

        private readonly List<GameObject> _cachedViews = new();

        public void Show(CatalogProductsResponse response)
        {
            ClearViews();
            _titleText.text = "Products Catalog";
            _responseText.text = JsonUtility.ToJson(response, true);
            gameObject.SetActive(true);

            foreach (CatalogProduct product in response.products)
            {
                CatalogProductView view = Instantiate(_catalogProductPrefab, _purchasesContainer);
                view.Setup(product, OnBuyButtonClick);
                _cachedViews.Add(view.gameObject);
            }
        }

        public void Show(PurchasedProductsResponse response)
        {
            ClearViews();
            _titleText.text = "Pending purchases";
            _responseText.text = $"Unconsumed items: {response.products.Length}";
            gameObject.SetActive(true);

            foreach (PurchasedProduct product in response.products)
            {
                PurchasedProductView view = Instantiate(_purchasedProductPrefab, _purchasesContainer);
                view.Setup(product, OnConsumeButtonClick);
                _cachedViews.Add(view.gameObject);
            }
        }

        public void ShowError(string error)
        {
            ClearViews();
            _titleText.text = "<color=\"red\">Error";
            _responseText.text = "<color=\"red\">" + error + "</color>";
            gameObject.SetActive(true);
        }

        public void Close()
        {
            ClearViews();
            gameObject.SetActive(false);
        }

        private void ClearViews()
        {
            foreach (GameObject product in _cachedViews) 
                Destroy(product);
            
            _cachedViews.Clear();
        }

        private void OnBuyButtonClick(CatalogProduct product) =>
            Billing.PurchaseProduct(product.id, OnPurchaseProductSuccess, ShowProductError, ServerTime.Date.ToString(CultureInfo.InvariantCulture));

        private void OnConsumeButtonClick(PurchasedProduct product) => 
            Billing.ConsumeProduct(product.purchaseToken, OnConsumeSuccess, ShowProductError);

        private void OnConsumeSuccess() => Billing.GetPurchasedProducts(Show, ShowError);

        private void OnPurchaseProductSuccess(PurchasedProduct response) =>
            _responseText.text = $"Purchased {response.productID}. Open purchased products to review pending items.";

        private void ShowProductError(string error) => 
            _responseText.text = "<color=\"red\">" + error + "</color>";
    }
}
