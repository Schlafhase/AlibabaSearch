const urlParams = new URLSearchParams(window.location.search);
const query = urlParams.get("query");

if (query.length > 100) {
  query = query.slice(0, 100);
}

// Source - https://stackoverflow.com/a/10232792
// Posted by Madbreaks, modified by community and me (Schlafhase). See post 'Timeline' for change history
// Retrieved 2026-12-19, License - CC BY-SA 4.0
function isEmptyOrSpaces(str) {
  return str === null || str.match(/^\s*$/) !== null;
}

if (isEmptyOrSpaces(query)) {
  window.location = "/";
}

document.querySelector("title").innerHTML =
  "Search results for " + urlParams.get("query");

document.querySelector("#query").value = query;

async function fetchResults() {
  try {
    const apiReturn = await fetch("/api?query=" + encodeURIComponent(query));
    console.log(apiReturn.status);
    if (apiReturn.status == 403) {
      resultsDiv.textContent =
        "Results cannot be displayed in accordance with relevant laws and regulations.";
      return -1;
    }
    return await apiReturn.json();
  } catch (error) {
    console.error(error);
  }
}

const resultsDiv = document.querySelector("#results");

console.log("hi");
document.addEventListener("DOMContentLoaded", async function () {
  console.log("loaded");
  const results = await fetchResults();

  if (results == -1) {
    return;
  }

  if (!results || results.length == 0) {
    resultsDiv.textContent = "No results";
    return;
  }
  console.log(results);

  for (var result of results) {
    const resultDiv = document.createElement("div");
    const resultHeader = document.createElement("a");
    const resultDescription = document.createElement("p");

    resultHeader.textContent = result.title;
    resultHeader.href = result.propaganda
      ? "/propaganda"
      : "/nothingburger?query=" + encodeURIComponent(query);
    resultDescription.textContent = result.description;

    resultDiv.className = "result";
    resultDiv.appendChild(resultHeader);
    resultDiv.appendChild(resultDescription);

    resultsDiv.appendChild(resultDiv);
  }
});
