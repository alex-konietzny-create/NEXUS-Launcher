(() => {
  const labels = {
    overview: "Overview", performance: "Performance", modpacks: "Modpacks",
    mods: "Discover Mods", versions: "Versions", instances: "My Instances",
    sync: "Folder Sync", settings: "Settings"
  };

  function showPage(pageName) {
    if (!labels[pageName]) return;
    document.querySelectorAll(".page").forEach(page => {
      page.classList.toggle("active-page", page.id === "page-" + pageName);
    });
    document.querySelectorAll(".nav-item[data-page]").forEach(button => {
      button.classList.toggle("active", button.dataset.page === pageName);
    });
    document.getElementById("current-section").textContent = labels[pageName];
  }

  document.querySelectorAll("[data-page]").forEach(button => {
    button.addEventListener("click", () => showPage(button.dataset.page));
  });
  document.querySelectorAll("[data-go]").forEach(button => {
    button.addEventListener("click", () => showPage(button.dataset.go));
  });
})();
