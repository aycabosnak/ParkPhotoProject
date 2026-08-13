namespace RentalParking.Api.Domain;

public static class ParkingMessages
{
    public const string CameraRequired =
        "Fotoğraf galeriden seçilemez. Kiralamayı bitirmek için kamerayla anlık çekim yapın.";

    public const string PhotoTooOld =
        "Bu fotoğraf anlık çekilmemiş görünüyor. Lütfen kamerayla yeni bir fotoğraf çekin.";

    public const string LocationRequired =
        "Konum bilgisi olmadan kiralama bitirilemez. Konum iznini açıp tekrar deneyin.";

    public const string LocationUnreliable =
        "Konum yeterince net değil. Açık alanda durup tekrar fotoğraf çekin.";

    public const string PhotoMissing = "Park fotoğrafı zorunludur.";

    public const string PhotoTooLarge = "Fotoğraf 10 MB sınırını aşıyor. Daha düşük çözünürlükle tekrar çekin.";

    public const string UnsupportedFormat = "Yalnızca JPEG, PNG veya WEBP fotoğraflar kabul edilir.";

    public const string TooDark = "Fotoğraf çok karanlık. Daha aydınlık bir noktadan tekrar çekin.";

    public const string TooBright = "Fotoğraf aşırı parlak. Farklı bir açıdan tekrar çekin.";

    public const string TooBlurry = "Fotoğraf net değil. Kamerayı sabit tutup tekrar çekin.";

    public const string TooSmall = "Fotoğraf çözünürlüğü yetersiz. Aracı yakından tekrar çekin.";

    public const string VehicleNotVisible = "Araç fotoğrafta net görünmüyor.";

    public const string CannotEvaluate =
        "Fotoğraf net değerlendirilemedi. Lütfen aracı ve çevresini gösterecek şekilde tekrar çekin.";

    public const string Approved = "Park uygun. Kiralama sonlandırıldı.";

    public const string MoveAndRetry = "Aracı düzeltip yeniden fotoğraf çekin.";

    public const string ReviewSubmitted = "Kayıt incelemeye gönderildi. Kiralama sizin tarafınızdan kapatıldı.";

    public const string ReviewNotAvailableYet =
        "İncelemeye göndermek için önce en az üç kez fotoğraf çekmeyi denemelisiniz.";

    public static string ForIssue(ParkingIssue issue) => issue switch
    {
        ParkingIssue.BlockingRoad => "Araç yolunu kapatıyor",
        ParkingIssue.BlockingSidewalk => "Kaldırımı engelliyor",
        ParkingIssue.BlockingBuildingEntrance => "Bina girişini kapatıyor",
        ParkingIssue.BlockingCrosswalk => "Yaya geçişini kapatıyor",
        ParkingIssue.BlockingPedestrianPath => "Yaya yolunu kapatıyor",
        ParkingIssue.OutsideParkingArea => "Park alanı dışında",
        ParkingIssue.VehicleNotVisible => VehicleNotVisible,
        ParkingIssue.PhotoUnclear => CannotEvaluate,
        ParkingIssue.StaleOrGalleryPhoto => PhotoTooOld,
        ParkingIssue.LocationUnreliable => LocationUnreliable,
        _ => "Park uygun değil"
    };

    public static ParkingIssue ParseIssue(string? raw) => (raw ?? string.Empty)
        .Trim()
        .ToLowerInvariant()
        .Replace('-', '_') switch
    {
        "blocking_road" or "road" => ParkingIssue.BlockingRoad,
        "blocking_sidewalk" or "sidewalk" => ParkingIssue.BlockingSidewalk,
        "blocking_building_entrance" or "building_entrance" or "entrance" => ParkingIssue.BlockingBuildingEntrance,
        "blocking_crosswalk" or "crosswalk" => ParkingIssue.BlockingCrosswalk,
        "blocking_pedestrian_path" or "pedestrian_path" => ParkingIssue.BlockingPedestrianPath,
        "outside_parking_area" or "outside_parking" => ParkingIssue.OutsideParkingArea,
        "vehicle_not_visible" => ParkingIssue.VehicleNotVisible,
        "unclear" or "photo_unclear" => ParkingIssue.PhotoUnclear,
        _ => ParkingIssue.None
    };

    public static bool IsObstruction(ParkingIssue issue) => issue is
        ParkingIssue.BlockingRoad or
        ParkingIssue.BlockingSidewalk or
        ParkingIssue.BlockingBuildingEntrance or
        ParkingIssue.BlockingCrosswalk or
        ParkingIssue.BlockingPedestrianPath or
        ParkingIssue.OutsideParkingArea;
}
