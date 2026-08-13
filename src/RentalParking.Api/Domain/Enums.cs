namespace RentalParking.Api.Domain;

public enum RentalStatus
{
    Active = 0,
    Completed = 1,
    PendingReview = 2
}

public enum CaptureSource
{
    Unknown = 0,
    Camera = 1,
    Gallery = 2
}

public enum ParkingDecision
{
    Approved = 0,
    Rejected = 1,
    Unclear = 2
}

public enum ParkingIssue
{
    None = 0,
    BlockingRoad = 1,
    BlockingSidewalk = 2,
    BlockingBuildingEntrance = 3,
    BlockingCrosswalk = 4,
    BlockingPedestrianPath = 5,
    OutsideParkingArea = 6,
    VehicleNotVisible = 7,
    PhotoUnclear = 8,
    StaleOrGalleryPhoto = 9,
    LocationUnreliable = 10
}

public enum ReviewStatus
{
    Pending = 0,
    ParkingAccepted = 1,
    ParkingRejected = 2
}
