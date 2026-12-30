using System;

namespace VervePlace.YandexGames
{
    public static class Billing
    {
        public static void Warmup(Action onSuccessCallback = null) => Warmup(onSuccessCallback, null);
        public static void Warmup(Action onSuccessCallback, Action<string> onErrorCallback) =>
            SdkRequests.Call(SdkOperation.Warmup, _ => onSuccessCallback?.Invoke(), onErrorCallback);

        public static void PurchaseProduct(string productId, Action<PurchasedProduct> onSuccessCallback = null,
            Action<string> onErrorCallback = null, string developerPayload = "") =>
            SdkRequests.Query(SdkOperation.Purchase, onSuccessCallback, onErrorCallback, productId, developerPayload);

        public static void GetPurchasedProducts(Action<PurchasedProductsResponse> onSuccessCallback,
            Action<string> onErrorCallback = null) =>
            SdkRequests.Query(SdkOperation.Purchases, onSuccessCallback, onErrorCallback);

        // Send the opaque receipt to your server for verification before granting anything.
        public static void PurchaseProductSigned(string productId, Action<string> onSignature,
            Action<string> onErrorCallback = null, string developerPayload = "") =>
            Signed(SdkOperation.PurchaseSigned, productId, developerPayload, onSignature, onErrorCallback);

        public static void GetPurchasedProductsSigned(Action<string> onSignature, Action<string> onErrorCallback = null) =>
            Signed(SdkOperation.PurchasesSigned, "", "", onSignature, onErrorCallback);

        [Serializable] private sealed class Receipt { public string signature = ""; }

        private static void Signed(SdkOperation operation, string id, string payload, Action<string> success, Action<string> error) =>
            SdkRequests.Query<Receipt>(operation, receipt =>
            {
                if (string.IsNullOrEmpty(receipt?.signature)) SdkRequests.Fail(error, "Missing signed purchase response.");
                else success?.Invoke(receipt.signature);
            }, error, id, payload);

        public static void GetProductsCatalog(Action<CatalogProductsResponse> onSuccessCallback,
            Action<string> onErrorCallback = null, CurrencyPictureSize currencyPictureSize = CurrencyPictureSize.medium) =>
            SdkRequests.Query(SdkOperation.Catalog, onSuccessCallback, onErrorCallback, currencyPictureSize.ToString());

        public static void ConsumeProduct(string purchasedProductToken, Action onSuccessCallback = null,
            Action<string> onErrorCallback = null) =>
            SdkRequests.Call(SdkOperation.Consume, _ => onSuccessCallback?.Invoke(), onErrorCallback, purchasedProductToken);
    }
}
