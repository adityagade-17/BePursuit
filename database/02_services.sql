-- Adds the starting services when the table is empty.
IF NOT EXISTS (SELECT 1 FROM [Services])
BEGIN
    INSERT INTO [Services] ([Name], [Slug], [Summary], [Description], [Icon], [Price], [DurationMinutes], [RequiresAddress], [IsActive], [DisplayOrder])
    VALUES
    (N'Doctor visit at home', N'doctor-visit-at-home', N'A general check-up without the travel or the queue.',
     N'A doctor comes to your home, listens to your concerns, examines you and explains the next steps. It suits older adults, young children and anyone who finds it hard to travel.' + NCHAR(10) + NCHAR(10) + N'Please keep earlier prescriptions and test reports ready for the visit.',
     N'house-heart', 800, 40, 1, 1, 1),
    (N'Online consultation', N'online-consultation', N'Speak to a doctor by video from your phone.',
     N'Talk to a doctor from wherever you are. Our team contacts you on your mobile number before the appointment with the details to join.' + NCHAR(10) + NCHAR(10) + N'Choose a quiet, well-lit place and keep your current medicines nearby. The doctor will tell you if you need to be seen in person.',
     N'camera-video', 400, 20, 0, 1, 2),
    (N'Home nursing', N'home-nursing', N'Dressings, injections and care after surgery.',
     N'A nurse visits to change dressings, give prescribed injections, check vital signs and support recovery after a hospital stay.' + NCHAR(10) + NCHAR(10) + N'For injections and medicines, please keep the doctor''s prescription ready.',
     N'bandaid', 600, 60, 1, 1, 3),
    (N'Lab tests at home', N'lab-tests-at-home', N'We collect the sample and share your report.',
     N'A technician collects your sample at home and takes it to the laboratory. We share the report when it is ready.' + NCHAR(10) + NCHAR(10) + N'Some tests need fasting. Our team will confirm how to prepare before the visit.',
     N'droplet', 300, 20, 1, 1, 4),
    (N'Physiotherapy', N'physiotherapy', N'Guided sessions for pain, injury and recovery.',
     N'A physiotherapist assesses how you move, guides you through exercises and leaves you with a simple plan to follow between sessions.' + NCHAR(10) + NCHAR(10) + N'Wear comfortable clothes and keep a small clear space ready.',
     N'person-arms-up', 700, 45, 1, 1, 5),
    (N'Medicine delivery', N'medicine-delivery', N'Send your prescription and get it delivered.',
     N'Choose a delivery time and keep your prescription ready. Our team calls to confirm the medicines and the total before anything is dispatched.' + NCHAR(10) + NCHAR(10) + N'Prescription medicines are supplied only against a valid prescription.',
     N'capsule', NULL, 30, 1, 1, 6),
    (N'X-ray and scans', N'x-ray-and-scans', N'We arrange a slot at a centre near you.',
     N'We book your X-ray or scan at a diagnostic centre close to you, so you do not have to call around. Our team confirms the centre and how to prepare.' + NCHAR(10) + NCHAR(10) + N'Please carry the doctor''s request on the day.',
     N'file-medical', 500, 30, 0, 1, 7),
    (N'Patient transport', N'patient-transport', N'Planned trips to and from hospital.',
     N'Book a vehicle for a planned hospital visit, discharge or transfer. Our team confirms the price from the distance and the support needed.' + NCHAR(10) + NCHAR(10) + N'This service is not for emergencies. In an emergency, call 112.',
     N'truck', NULL, 60, 1, 1, 8);
END;
GO
