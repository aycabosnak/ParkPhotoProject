const listEl = document.getElementById("review-list");
const statusEl = document.getElementById("queue-status");

load();

async function load() {
  try {
    const response = await fetch("/api/reviews");
    const items = await response.json();
    if (!Array.isArray(items) || items.length === 0) {
      statusEl.textContent = "Bekleyen inceleme yok.";
      listEl.innerHTML = "";
      return;
    }

    const pending = items.filter((item) => item.status === "Pending").length;
    statusEl.textContent = `${items.length} kayıt · ${pending} bekliyor`;
    listEl.innerHTML = items.map(card).join("");
    listEl.querySelectorAll("[data-action]").forEach((button) => {
      button.addEventListener("click", () => resolve(button));
    });
  } catch (error) {
    statusEl.textContent = error.message || "Kuyruk yüklenemedi.";
  }
}

function card(item) {
  const badge = badgeFor(item.status);
  const maps = `https://maps.google.com/?q=${item.latitude},${item.longitude}`;
  const disabled = item.status === "Pending" ? "" : "disabled";
  return `
    <article class="card review-card" data-id="${item.reviewId}">
      <img src="${item.photoUrl}" alt="Park fotoğrafı" />
      <p class="meta-row"><span class="badge ${badge.className}">${badge.label}</span> ${item.vehiclePlate} · ${item.userName}</p>
      <p>${item.lastMessage}</p>
      <p class="meta-row"><a href="${maps}" target="_blank" rel="noreferrer">Konum: ${item.latitude.toFixed(5)}, ${item.longitude.toFixed(5)}</a></p>
      <textarea placeholder="Operatör notu (isteğe bağlı)" ${disabled}>${item.staffNote ?? ""}</textarea>
      <div class="review-actions">
        <button class="btn primary" data-action="accept" ${disabled} type="button">Park uygun</button>
        <button class="btn ghost" data-action="reject" ${disabled} type="button">Park uygun değil</button>
      </div>
    </article>
  `;
}

function badgeFor(status) {
  if (status === "ParkingAccepted") {
    return { className: "ok", label: "Uygun" };
  }
  if (status === "ParkingRejected") {
    return { className: "bad", label: "Uygun değil" };
  }
  return { className: "pending", label: "Bekliyor" };
}

async function resolve(button) {
  const cardEl = button.closest("[data-id]");
  const reviewId = cardEl.dataset.id;
  const note = cardEl.querySelector("textarea").value;
  button.disabled = true;
  try {
    const response = await fetch(`/api/reviews/${reviewId}/resolve`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        accepted: button.dataset.action === "accept",
        staffNote: note
      })
    });
    const data = await response.json().catch(() => ({}));
    if (!response.ok) {
      throw new Error(data.message || "Sonuç kaydedilemedi.");
    }
    await load();
  } catch (error) {
    statusEl.textContent = error.message;
    button.disabled = false;
  }
}
