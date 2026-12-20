const input = document.getElementById("query");
const suggestions = document.getElementById("suggestions");

let timeout;

input.addEventListener("input", () => {
  clearTimeout(timeout);

  const query = input.value.trim();

  if (!query) {
    suggestions.style.display = "none";
    return;
  }

  timeout = setTimeout(async () => {
    const results = [
      "weird internet outage",
      "why can't i find the information i'm looking for",
      "where is my best friend?",
      "protests in hong kong",
      "chinese internet censorship",
    ];

    suggestions.replaceChildren();

    for (const result of results) {
      const item = document.createElement("div");
      item.className = "suggestion";
      item.textContent = result;

      item.addEventListener("click", () => {
        input.value = result;
        suggestions.style.display = "none";
        input.form.requestSubmit();
      });

      suggestions.appendChild(item);
    }

    suggestions.style.display = results.length ? "block" : "none";
  }, 250);
});
