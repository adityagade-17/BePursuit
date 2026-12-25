import { api, settings } from "./api.js";

const SCRIPT = "https://checkout.razorpay.com/v1/checkout.js";
let loading;

function loadRazorpay() {
  loading ??= new Promise((resolve, reject) => {
    const script = document.createElement("script");
    script.src = SCRIPT;
    script.onload = resolve;
    script.onerror = () => {
      loading = undefined;
      reject(new Error("The payment window could not be opened. Please check your connection and try again."));
    };
    document.head.append(script);
  });
  return loading;
}

/** Opens the payment window. Resolves with the booking once paid, or null if the person closes the window. */
export async function pay(bookingId) {
  const order = await api("payments/order", { method: "POST", body: { bookingId } });
  await loadRazorpay();
  const { siteName, paymentWindowMinutes } = await settings;
  return new Promise((resolve, reject) => {
    new Razorpay({
      key: order.key,
      order_id: order.orderId,
      amount: order.amountInPaise,
      currency: order.currency,
      name: siteName,
      description: `Booking ${order.reference}`,
      prefill: { name: order.name, email: order.email, contact: order.phone },
      theme: { color: "#1f3fd1" },
      timeout: paymentWindowMinutes * 60,
      modal: { ondismiss: () => resolve(null) },
      handler: result => api("payments/verify", {
        method: "POST",
        body: { orderId: result.razorpay_order_id, paymentId: result.razorpay_payment_id, signature: result.razorpay_signature }
      }).then(resolve, reject)
    }).open();
  });
}
