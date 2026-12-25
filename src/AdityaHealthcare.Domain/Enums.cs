namespace AdityaHealthcare.Domain;

public enum UserRole { Patient, Staff, Admin }

public enum BookingStatus { PendingPayment, Confirmed, Completed, Cancelled, NoShow }

public enum PaymentMethod { Online, AtVisit }

/// <summary>Due: nothing received yet. RefundPending: money received, refund not confirmed by the gateway.</summary>
public enum PaymentStatus { Due, Paid, RefundPending, Refunded, Cancelled }

public enum EnquiryStatus { New, Contacted, Closed }
