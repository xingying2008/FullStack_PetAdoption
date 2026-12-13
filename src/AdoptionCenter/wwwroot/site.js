document.addEventListener("submit", event => {
  const message = event.target.dataset.confirm;
  if (message && !window.confirm(message)) event.preventDefault();
});
function showFallback(image) {
  const picture = image.closest(".picture");
  if (!picture) return;
  image.hidden = true;
  const fallback = picture.querySelector(".photo-empty");
  if (fallback) fallback.hidden = false;
}
document.addEventListener("error", event => {
  if (event.target instanceof HTMLImageElement) showFallback(event.target);
}, true);
document.querySelectorAll(".picture img").forEach(image => {
  if (image.complete && image.naturalWidth === 0) showFallback(image);
});

const statusLink = document.querySelector("[data-status-url]");
if (statusLink) {
  statusLink.addEventListener("click", async event => {
    event.preventDefault();
    const feedback = document.getElementById("status-feedback");
    feedback.textContent = "Checking…";
    try {
      const response = await fetch(statusLink.dataset.statusUrl, {
        credentials: "same-origin", cache: "no-store", headers: { Accept: "application/json" }
      });
      if (response.status === 401 || response.status === 404) {
        window.location.assign(statusLink.href);
        return;
      }
      if (!response.ok) throw new Error("Status check failed");
      const application = await response.json();
      if (application.version !== statusLink.dataset.version) {
        window.location.reload();
        return;
      }
      feedback.textContent = "Status is up to date.";
    } catch {
      feedback.textContent = "Could not check the status. Try again.";
    }
  });
}
