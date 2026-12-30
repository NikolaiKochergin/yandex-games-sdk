const yandexMetricaLibrary = {
  $yandexMetrica: {
    yandexMetricaSend: function (eventName, eventData) {
      if (typeof ym !== 'function' || !window.yandexMetricaCounterId) return;
      try {
        const eventDataJson = eventData === '' ? undefined : JSON.parse(eventData);
        ym(window.yandexMetricaCounterId, 'reachGoal', eventName, eventDataJson);
      } catch (error) {
        console.warn('Yandex Metrica event could not be sent.', error.message);
      }
    },
  },

  YandexMetricaSend: function (eventNamePtr, eventDataPtr) {
    const eventName = UTF8ToString(eventNamePtr);
    const eventData = UTF8ToString(eventDataPtr);
    yandexMetrica.yandexMetricaSend(eventName, eventData);
  },
}

autoAddDeps(yandexMetricaLibrary, '$yandexMetrica');
mergeInto(LibraryManager.library, yandexMetricaLibrary);
