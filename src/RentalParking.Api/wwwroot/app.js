const USER_ID = "11111111-1111-1111-1111-111111111111";
const headers = { "X-User-Id": USER_ID };

const rentalMeta = document.getElementById("rental-meta");
const cameraCard = document.getElementById("camera-card");
const previewCard = document.getElementById("preview-card");
const preview = document.getElementById("preview");
const statusCard = document.getElementById("status-card");
const statusTitle = document.getElementById("status-title");
const statusText = document.getElementById("status-text");
const startBtn = document.getElementById("start-btn");
const retryBtn = document.getElementById("retry-btn");
const reviewBtn = document.getElementById("review-btn");
const resetBtn = document.getElementById("reset-btn");
const shutter = document.getElementById("shutter");
const video = document.getElementById("camera");

let rental = null;
let session = null;
let stream = null;
let previewUrl = null;

init();

startBtn.addEventListener("click", beginEndFlow);
retryBtn.addEventListener("click", beginEndFlow);
shutter.addEventListener("click", captureAndInspect);
reviewBtn.addEventListener("click", submitReview);
resetBtn.addEventListener("click", resetDemo);

async function init() {
  try {
    const response = await api("/api/rentals/active");
    if (response.status === 404) {
      rental = null;
      rentalMeta.textContent = "Aktif kiralama yok.";
      setStatus("Kiralama yok", "Tamamlanmış veya bekleyen bir kiralama yok. Demo için sıfırlayabilirsiniz.", "");
      hide(startBtn, retryBtn, reviewBtn, cameraCard, previewCard);
      return;
    }

    rental = await readJson(response);
    renderRental();
    if (rental.status === "Active") {
      await beginEndFlow();
    }
  } catch (error) {
    setStatus("Kamera açılamadı", error.message, "bad");
    startBtn.classList.remove("hidden");
  }
}

function renderRental() {
  rentalMeta.textContent = `${rental.vehiclePlate} · ${rental.vehicleModel}`;
  if (rental.status === "PendingReview") {
    hide(startBtn, retryBtn, reviewBtn, cameraCard);
    setStatus("İncelemede", "Kiralama incelemeye gönderildi. Park fotoğrafı ve konum kayda işlendi.", "warn");
  }
}

async function beginEndFlow() {
  try {
    hide(startBtn, retryBtn);
    reviewBtn.classList.toggle("hidden", !rental.canSubmitForReview);
    const sessionResponse = await api(`/api/rentals/${rental.rentalId}/end/session`, { method: "POST" });
    session = await readJson(sessionResponse);
    await startCamera();
    cameraCard.classList.remove("hidden");
    previewCard.classList.add("hidden");
    setStatus("Fotoğraf çekin", session.instruction, "");
  } catch (error) {
    hide(cameraCard);
    startBtn.classList.remove("hidden");
    setStatus("Kamera gerekli", error.message, "bad");
  }
}

async function startCamera() {
  stopCamera();
  const constraints = [
    { video: { facingMode: { ideal: "environment" }, width: { ideal: 1280 }, height: { ideal: 720 } }, audio: false },
    { video: true, audio: false }
  ];

  let lastError;
  for (const constraint of constraints) {
    try {
      stream = await navigator.mediaDevices.getUserMedia(constraint);
      video.srcObject = stream;
      await video.play();
      return;
    } catch (error) {
      lastError = error;
    }
  }

  throw new Error("Kamera açılamadı. Kiralamayı bitirmek için anlık kamera zorunludur; galeri kullanılamaz.");
}

async function captureAndInspect() {
  if (!stream || !session) {
    return;
  }

  shutter.disabled = true;
  try {
    const blob = await snapshot();
    showPreview(blob);
    stopCamera();
    cameraCard.classList.add("hidden");
    setStatus("Kontrol ediliyor", "Park fotoğrafı sistem tarafından inceleniyor…", "");

    const position = await getPosition();
    const form = new FormData();
    form.append("SessionId", session.sessionId);
    form.append("Photo", blob, "parking.jpg");
    form.append("Latitude", String(position.coords.latitude));
    form.append("Longitude", String(position.coords.longitude));
    if (Number.isFinite(position.coords.accuracy)) {
      form.append("AccuracyMeters", String(position.coords.accuracy));
    }
    form.append("CapturedAt", new Date().toISOString());
    form.append("CaptureSource", "Camera");

    const response = await fetch(`/api/rentals/${rental.rentalId}/end/inspect`, {
      method: "POST",
      headers,
      body: form
    });
    const result = await readJson(response);
    renderInspectResult(result);
  } catch (error) {
    setStatus("Tekrar deneyin", error.message, "bad");
    retryBtn.classList.remove("hidden");
  } finally {
    shutter.disabled = false;
  }
}

function renderInspectResult(result) {
  rental.canSubmitForReview = result.canSubmitForReview;
  rental.unsuccessfulPhotoAttempts = result.attemptCount;
  reviewBtn.classList.toggle("hidden", !result.canSubmitForReview);

  if (result.rentalEnded) {
    hide(retryBtn, reviewBtn, cameraCard);
    rentalMeta.textContent = `${rental.vehiclePlate} · kiralama bitti`;
    setStatus("Park uygun", result.message, "ok");
    return;
  }

  retryBtn.classList.remove("hidden");
  const reviewHint = result.canSubmitForReview
    ? " Sistem birkaç kez emin olamadı; kaydı incelemeye de gönderebilirsiniz."
    : "";
  if (result.outcome === "rejected") {
    setStatus(
      result.reason || "Park uygun değil",
      `Aracı düzeltip yeniden fotoğraf çekin.${reviewHint}`,
      "bad");
    return;
  }

  setStatus("Fotoğraf net değil", `${result.message}${reviewHint}`, "warn");
}

async function submitReview() {
  try {
    const response = await api(`/api/rentals/${rental.rentalId}/end/review`, { method: "POST" });
    const result = await readJson(response);
    stopCamera();
    hide(cameraCard, retryBtn, reviewBtn, startBtn);
    setStatus("İncelemeye gönderildi", result.message, "warn");
  } catch (error) {
    setStatus("Gönderilemedi", error.message, "bad");
  }
}

async function resetDemo() {
  const response = await api("/api/dev/reset-rental", { method: "POST" });
  await readJson(response);
  stopCamera();
  hide(cameraCard, previewCard, retryBtn, reviewBtn, startBtn);
  await init();
}

function snapshot() {
  const canvas = document.createElement("canvas");
  canvas.width = video.videoWidth || 1280;
  canvas.height = video.videoHeight || 720;
  const context = canvas.getContext("2d");
  context.drawImage(video, 0, 0, canvas.width, canvas.height);
  return new Promise((resolve, reject) => {
    canvas.toBlob((blob) => {
      if (!blob) {
        reject(new Error("Fotoğraf oluşturulamadı. Tekrar çekin."));
        return;
      }
      resolve(blob);
    }, "image/jpeg", 0.88);
  });
}

function showPreview(blob) {
  if (previewUrl) {
    URL.revokeObjectURL(previewUrl);
  }
  previewUrl = URL.createObjectURL(blob);
  preview.src = previewUrl;
  previewCard.classList.remove("hidden");
}

function getPosition() {
  return new Promise((resolve, reject) => {
    if (!navigator.geolocation) {
      reject(new Error("Konum bu tarayıcıda yok. Konum olmadan kiralama bitmez."));
      return;
    }
    navigator.geolocation.getCurrentPosition(resolve, () => {
      reject(new Error("Konum izni gerekli. İzni açıp tekrar deneyin."));
    }, { enableHighAccuracy: true, timeout: 10000, maximumAge: 0 });
  });
}

function stopCamera() {
  if (!stream) {
    return;
  }
  for (const track of stream.getTracks()) {
    track.stop();
  }
  stream = null;
  video.srcObject = null;
}

function setStatus(title, message, kind) {
  statusTitle.textContent = title;
  statusText.textContent = message;
  statusCard.classList.remove("ok", "bad", "warn");
  if (kind) {
    statusCard.classList.add(kind);
  }
}

function hide(...elements) {
  for (const element of elements) {
    element.classList.add("hidden");
  }
}

async function api(url, init = {}) {
  return fetch(url, {
    ...init,
    headers: { ...headers, ...(init.headers ?? {}) }
  });
}

async function readJson(response) {
  const data = await response.json().catch(() => ({}));
  if (!response.ok) {
    throw new Error(data.message || "İşlem başarısız.");
  }
  return data;
}
