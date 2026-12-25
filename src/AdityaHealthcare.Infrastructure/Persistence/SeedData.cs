using AdityaHealthcare.Domain.Entities;

namespace AdityaHealthcare.Infrastructure.Persistence;

/// <summary>Starting services. Names, prices and text can all be changed in the admin dashboard.</summary>
public static class SeedData
{
    public static IEnumerable<HealthService> Services() =>
    [
        Create(1, "Doctor visit at home", "doctor-visit-at-home", "house-heart", 800, 40, true,
            "A general check-up without the travel or the queue.",
            "A doctor comes to your home, listens to your concerns, examines you and explains the next steps. It suits older adults, young children and anyone who finds it hard to travel.\n\nPlease keep earlier prescriptions and test reports ready for the visit."),
        Create(2, "Online consultation", "online-consultation", "camera-video", 400, 20, false,
            "Speak to a doctor by video from your phone.",
            "Talk to a doctor from wherever you are. Our team contacts you on your mobile number before the appointment with the details to join.\n\nChoose a quiet, well-lit place and keep your current medicines nearby. The doctor will tell you if you need to be seen in person."),
        Create(3, "Home nursing", "home-nursing", "bandaid", 600, 60, true,
            "Dressings, injections and care after surgery.",
            "A nurse visits to change dressings, give prescribed injections, check vital signs and support recovery after a hospital stay.\n\nFor injections and medicines, please keep the doctor's prescription ready."),
        Create(4, "Lab tests at home", "lab-tests-at-home", "droplet", 300, 20, true,
            "We collect the sample and share your report.",
            "A technician collects your sample at home and takes it to the laboratory. We share the report when it is ready.\n\nSome tests need fasting. Our team will confirm how to prepare before the visit."),
        Create(5, "Physiotherapy", "physiotherapy", "person-arms-up", 700, 45, true,
            "Guided sessions for pain, injury and recovery.",
            "A physiotherapist assesses how you move, guides you through exercises and leaves you with a simple plan to follow between sessions.\n\nWear comfortable clothes and keep a small clear space ready."),
        Create(6, "Medicine delivery", "medicine-delivery", "capsule", null, 30, true,
            "Send your prescription and get it delivered.",
            "Choose a delivery time and keep your prescription ready. Our team calls to confirm the medicines and the total before anything is dispatched.\n\nPrescription medicines are supplied only against a valid prescription."),
        Create(7, "X-ray and scans", "x-ray-and-scans", "file-medical", 500, 30, false,
            "We arrange a slot at a centre near you.",
            "We book your X-ray or scan at a diagnostic centre close to you, so you do not have to call around. Our team confirms the centre and how to prepare.\n\nPlease carry the doctor's request on the day."),
        Create(8, "Patient transport", "patient-transport", "truck", null, 60, true,
            "Planned trips to and from hospital.",
            "Book a vehicle for a planned hospital visit, discharge or transfer. Our team confirms the price from the distance and the support needed.\n\nThis service is not for emergencies. In an emergency, call 112.")
    ];

    private static HealthService Create(
        int order, string name, string slug, string icon, decimal? price, int minutes, bool needsAddress,
        string summary, string description) => new()
    {
        Name = name,
        Slug = slug,
        Icon = icon,
        Price = price,
        DurationMinutes = minutes,
        RequiresAddress = needsAddress,
        Summary = summary,
        Description = description,
        DisplayOrder = order
    };
}
