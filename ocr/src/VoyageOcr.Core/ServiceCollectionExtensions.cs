using VoyageOcr.Core.HotelReceipts;
using VoyageOcr.Core.MealReceipts;
using VoyageOcr.Core.Ocr;
using VoyageOcr.Core.TrainReceipts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace VoyageOcr.Core;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers Tesseract OCR and the meal receipt reader. Bind options separately if needed.</summary>
    public static IServiceCollection AddMealReceiptOcr(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<TesseractOcrOptions>();
        services.AddOptions<MealReceiptOptions>();
        services.TryAddSingleton<IOcrEngine, TesseractOcrEngine>();
        services.TryAddSingleton<MealReceiptExtractor>();
        services.TryAddSingleton<MealReceiptReader>();
        return services;
    }

    /// <summary>Registers the train receipt (SNCF Connect PDF) reader. Text layer only, no OCR.</summary>
    public static IServiceCollection AddTrainReceiptPdf(this IServiceCollection services)
    {
        services.TryAddSingleton<TrainReceiptExtractor>();
        services.TryAddSingleton<TrainReceiptReader>();
        return services;
    }

    /// <summary>Registers the hotel receipt / invoice (PDF) reader. Text layer only, no OCR.</summary>
    public static IServiceCollection AddHotelReceiptPdf(this IServiceCollection services)
    {
        services.TryAddSingleton<HotelReceiptExtractor>();
        services.TryAddSingleton<HotelReceiptReader>();
        return services;
    }
}
