const state = {
  view: "home",
  library: [],
  config: {},
  engineStatus: {},
  engineStarting: false,
  selectedMonitor: "",
  heroItems: [],
  heroIndex: 0,
  heroTimer: null,
  exploreSource: "all",
  exploreCategory: "trending",
  exploreRes: "all",
  exploreQuery: "",
  exploreItems: [],
  exploreNextPage: 1,
  explorePagesLoaded: 0,
  exploreHasMore: true,
  exploreLoadingMore: false,
  exploreFeedVersion: 0,
  mediaFilter: "all",
  mediaSearch: "",
  detailItem: null,
  pendingRequests: {},
  activeHoverCard: null,
};

let reqSeq = 1;
function post(msg) {
  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.postMessage(msg);
  }
}

function escapeHtml(s) {
  return String(s || "")
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

function formatBytes(b) {
  if (!b || b <= 0) return "";
  if (b < 1024 * 1024) return (b / 1024).toFixed(0) + " KB";
  return (b / (1024 * 1024)).toFixed(1) + " MB";
}

// Sliding pill indicator for Wallper segmented navbar
function updateSegIndicator() {
  const indicator = document.getElementById("segIndicator");
  const activeBtn = document.querySelector(".seg-btn.active");
  if (!indicator || !activeBtn) return;
  indicator.style.width = activeBtn.offsetWidth + "px";
  indicator.style.transform = `translateX(${activeBtn.offsetLeft - 4}px)`;
}

function switchView(view, skipAutoLoad) {
  state.view = view;
  document.querySelectorAll(".seg-btn").forEach((b) => b.classList.toggle("active", b.dataset.view === view));
  updateSegIndicator();
  document.querySelectorAll(".view").forEach((v) => v.classList.toggle("active", v.id === "view-" + view));
  document.querySelector(".viewport").scrollTop = 0;
  syncHeroPlayback();
  if (view === "explore" && !skipAutoLoad && !state.exploreItems.length) {
    loadExploreFeed();
  }
}

document.querySelectorAll(".seg-btn").forEach((btn) => {
  btn.addEventListener("click", () => switchView(btn.dataset.view));
});
window.addEventListener("resize", updateSegIndicator);
requestAnimationFrame(updateSegIndicator);

// Floating search bar + Ctrl+K shortcut
const navSeg = document.getElementById("navSegmented");
const searchWrap = document.getElementById("searchBarWrap");
const globalSearch = document.getElementById("globalSearchInput");

function openTopSearch() {
  navSeg.classList.add("hidden");
  searchWrap.classList.remove("hidden");
  globalSearch.focus();
  globalSearch.select();
}
function closeTopSearch() {
  searchWrap.classList.add("hidden");
  navSeg.classList.remove("hidden");
  updateSegIndicator();
}

document.getElementById("btnSearchToggle").addEventListener("click", () => {
  if (searchWrap.classList.contains("hidden")) openTopSearch();
  else closeTopSearch();
});
document.getElementById("btnSearchClose").addEventListener("click", closeTopSearch);

globalSearch.addEventListener("keydown", (e) => {
  if (e.key === "Enter") {
    const q = globalSearch.value.trim();
    state.exploreQuery = q;
    document.getElementById("exploreSearchInput").value = q;
    closeTopSearch();
    switchView("explore", true);
    loadExploreFeed();
  } else if (e.key === "Escape") {
    closeTopSearch();
  }
});

// Modals
function openModal(id) {
  document.getElementById(id).classList.remove("hidden");
  syncHeroPlayback();
}
function closeModal(id) {
  const el = document.getElementById(id);
  el.classList.add("hidden");
  if (id === "detailModal") {
    const v = document.getElementById("detailVideo");
    v.pause();
    v.removeAttribute("src");
    v.load();
    v.classList.add("is-hidden");
  }
  syncHeroPlayback();
}
document.querySelectorAll("[data-close]").forEach((el) => {
  el.addEventListener("click", () => closeModal(el.dataset.close));
});

window.addEventListener("keydown", (e) => {
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
    e.preventDefault();
    openTopSearch();
    return;
  }
  if (e.key === "Escape") {
    document.querySelectorAll(".modal:not(.hidden)").forEach((m) => closeModal(m.id));
  } else if (state.view === "home" && !document.querySelector(".modal:not(.hidden)") && document.activeElement.tagName !== "INPUT") {
    if (e.key === "ArrowLeft") stepHero(-1);
    if (e.key === "ArrowRight") stepHero(1);
  }
});

document.getElementById("btnOpenDisplays").addEventListener("click", () => openModal("displaysModal"));
document.getElementById("btnOpenImport").addEventListener("click", () => openModal("importModal"));
document.getElementById("btnOpenSettings").addEventListener("click", () => openModal("settingsModal"));
document.getElementById("btnEnginePill").addEventListener("click", () => {
  if (state.engineStatus && state.engineStatus.ok) {
    post({ action: "togglePause" });
  } else {
    triggerEngineStart();
  }
});
document.getElementById("btnStartEngine").addEventListener("click", triggerEngineStart);
document.getElementById("btnRestartEngine").addEventListener("click", () => {
  state.engineStarting = true;
  renderEngineStatus();
  post({ action: "restartEngine" });
});

function triggerEngineStart() {
  state.engineStarting = true;
  renderEngineStatus();
  post({ action: "startEngine" });
}

// Native Feed Requests
function fetchNativeFeed(source, category, query, cb, page = 1, pageCount = 1) {
  const id = "req_" + reqSeq++;
  state.pendingRequests[id] = cb;
  post({ action: "fetchFeed", requestId: id, source, category, query, page, pageCount });
}

function loadHomeShelves() {
  renderSkeletonTrack("track-recommended", 6);
  renderSkeletonTrack("track-4k", 6);
  renderSkeletonTrack("track-anime", 6);
  renderSkeletonTrack("track-nature", 6);

  fetchNativeFeed("all", "trending", "", (items) => {
    const heroCandidates = items.filter((i) => i.thumbUrl).slice(0, 8);
    state.heroItems = heroCandidates;
    state.heroIndex = 0;
    renderHero();
    startHeroAutoRotate();
    renderShelf("track-recommended", items.slice(0, 32));
    setTimeout(() => fetchNativeFeed("motionbgs", "4k", "", (it) => renderShelf("track-4k", it), 1, 2), 80);
    setTimeout(() => fetchNativeFeed("all", "anime", "", (it) => renderShelf("track-anime", it), 1, 2), 160);
    setTimeout(() => fetchNativeFeed("all", "nature", "", (it) => renderShelf("track-nature", it), 1, 2), 240);
  }, 1, 2);
}

function renderSkeletonTrack(elId, count) {
  const el = document.getElementById(elId);
  el.innerHTML = Array.from({ length: count })
    .map(() => `<div class="w-card skeleton"></div>`)
    .join("");
}

function syncHeroPlayback() {
  const vid = document.getElementById("heroVideo");
  const modalOpen = !!document.querySelector(".modal:not(.hidden)");
  if (state.view !== "home" || modalOpen) {
    if (!vid.paused) vid.pause();
  } else if (vid.getAttribute("src")) {
    vid.play().catch(() => {});
  }
}

function startHeroAutoRotate() {
  clearInterval(state.heroTimer);
  state.heroTimer = setInterval(() => {
    const modalOpen = !!document.querySelector(".modal:not(.hidden)");
    if (state.view === "home" && !modalOpen && state.heroItems.length > 1) {
      stepHero(1);
    }
  }, 11000);
}

function stepHero(delta) {
  if (!state.heroItems.length) return;
  state.heroIndex = (state.heroIndex + delta + state.heroItems.length) % state.heroItems.length;
  renderHero();
  startHeroAutoRotate();
}

// Hero Carousel with smooth crossfade
function renderHero() {
  const items = state.heroItems;
  if (!items.length) return;
  const item = items[state.heroIndex % items.length];

  const poster = document.getElementById("heroPoster");
  const vid = document.getElementById("heroVideo");
  const content = document.getElementById("heroContent");

  content.classList.add("is-fading");
  poster.classList.add("is-entering");

  setTimeout(() => {
    poster.src = item.thumbUrl || "";
    poster.onload = () => poster.classList.remove("is-entering");
    setTimeout(() => poster.classList.remove("is-entering"), 120);

    vid.pause();
    vid.classList.add("is-hidden");
    if (item.previewVideoUrl) {
      vid.oncanplay = () => {
        vid.classList.remove("is-hidden");
        syncHeroPlayback();
      };
      vid.src = item.previewVideoUrl;
    } else {
      vid.removeAttribute("src");
    }

    document.getElementById("heroEyebrow").textContent = `${item.category || "FEATURED"} • ${item.source}`;
    document.getElementById("heroTitle").textContent = item.title;
    document.getElementById("heroMeta").textContent = `${item.resolution || "HD"} • Free Loop • ${item.source}`;
    content.classList.remove("is-fading");
  }, 140);

  const dots = document.getElementById("heroDots");
  dots.innerHTML = items
    .map((_, i) => `<button class="hero-dot ${i === state.heroIndex ? "active" : ""}" data-hdot="${i}"></button>`)
    .join("");
  dots.querySelectorAll("[data-hdot]").forEach((d) => {
    d.addEventListener("click", () => {
      state.heroIndex = Number(d.dataset.hdot);
      renderHero();
      startHeroAutoRotate();
    });
  });
}

document.getElementById("heroPrev").addEventListener("click", () => stepHero(-1));
document.getElementById("heroNext").addEventListener("click", () => stepHero(1));
document.getElementById("btnHeroView").addEventListener("click", () => {
  const item = state.heroItems[state.heroIndex];
  if (item) openDetailModal(item);
});
document.getElementById("btnHeroApply").addEventListener("click", () => {
  const item = state.heroItems[state.heroIndex];
  if (item) downloadAndApplyRemote(item, true);
});

// Shelf & Card Rendering
function buildRemoteCardHtml(item, idx, listKey) {
  return `
    <div class="w-card" data-list="${listKey}" data-idx="${idx}">
      <img src="${escapeHtml(item.thumbUrl)}" loading="lazy" alt="" />
      ${item.previewVideoUrl ? `<video muted loop preload="none" playsinline data-pv="${escapeHtml(item.previewVideoUrl)}"></video>` : ""}
      <div class="w-card-grad"></div>
      <div class="w-card-top">
        <span class="w-pill">${escapeHtml(item.resolution || "HD")}</span>
        <span class="w-pill">${escapeHtml(item.source)}</span>
      </div>
      <div class="w-card-bottom">
        <div style="min-width:0">
          <div class="w-card-title">${escapeHtml(item.title)}</div>
          <div class="w-card-sub">${escapeHtml(item.category || "")}</div>
        </div>
        <button class="w-card-quick" data-quick-idx="${idx}" data-quick-list="${listKey}">Apply</button>
      </div>
    </div>`;
}

const cardLists = {};
function renderShelf(trackId, items) {
  const el = document.getElementById(trackId);
  cardLists[trackId] = items;
  if (!items.length) {
    el.innerHTML = `<div class="section-sub">No wallpapers returned for this feed right now.</div>`;
    return;
  }
  el.innerHTML = items.map((it, i) => buildRemoteCardHtml(it, i, trackId)).join("");
  wireCardInteractions(el);
}

function stopCardPreview(card) {
  if (!card) return;
  clearTimeout(card._hoverTimer);
  const vid = card.querySelector("video");
  card.classList.remove("playing");
  if (vid) {
    vid.pause();
    if (vid.dataset.pv) {
      vid.removeAttribute("src");
      vid.load();
    }
  }
}

function wireCardInteractions(container) {
  container.querySelectorAll(".w-card").forEach((card) => {
    const vid = card.querySelector("video");
    if (vid) {
      card.addEventListener("mouseenter", () => {
        if (state.activeHoverCard && state.activeHoverCard !== card) {
          stopCardPreview(state.activeHoverCard);
        }
        state.activeHoverCard = card;
        card._hoverTimer = setTimeout(() => {
          if (!vid.getAttribute("src") && vid.dataset.pv) vid.src = vid.dataset.pv;
          vid.play().then(() => card.classList.add("playing")).catch(() => {});
        }, 140);
      });
      card.addEventListener("mouseleave", () => {
        stopCardPreview(card);
        if (state.activeHoverCard === card) state.activeHoverCard = null;
      });
    }
    card.addEventListener("click", (e) => {
      if (e.target.closest("[data-quick-idx]")) return;
      const list = cardLists[card.dataset.list];
      const item = list && list[Number(card.dataset.idx)];
      if (item) openDetailModal(item);
    });
  });

  container.querySelectorAll("[data-quick-idx]").forEach((btn) => {
    btn.addEventListener("click", (e) => {
      e.stopPropagation();
      const list = cardLists[btn.dataset.quickList];
      const item = list && list[Number(btn.dataset.quickIdx)];
      if (item) downloadAndApplyRemote(item, true);
    });
  });
}

// Detail Modal
function openDetailModal(item) {
  state.detailItem = Object.assign({}, item);
  document.getElementById("detailPoster").src = item.thumbUrl || "";
  document.getElementById("detailEyebrow").textContent = `${item.category || "LIVE WALLPAPER"} • ${item.source}`;
  document.getElementById("detailTitle").textContent = item.title;
  document.getElementById("detailMeta").textContent = `${item.resolution || "HD"} • Free Download`;

  const v = document.getElementById("detailVideo");
  v.classList.add("is-hidden");
  if (item.previewVideoUrl) {
    v.oncanplay = () => v.classList.remove("is-hidden");
    v.src = item.previewVideoUrl;
    v.play().catch(() => {});
  }

  openModal("detailModal");

  if (item.detailUrl) {
    const reqId = "det_" + reqSeq++;
    state.pendingRequests[reqId] = (res) => {
      if (!state.detailItem) return;
      if (res.downloadUrl) state.detailItem.downloadUrl = res.downloadUrl;
      if (res.previewVideoUrl) {
        state.detailItem.previewVideoUrl = res.previewVideoUrl;
        if (v.classList.contains("is-hidden")) {
          v.oncanplay = () => v.classList.remove("is-hidden");
          v.src = res.previewVideoUrl;
          v.play().catch(() => {});
        }
      }
    };
    post({
      action: "resolveDetail",
      requestId: reqId,
      source: item.source,
      detailUrl: item.detailUrl,
      downloadUrl: item.downloadUrl || "",
      previewVideoUrl: item.previewVideoUrl || "",
    });
  }
}

document.getElementById("btnDetailApply").addEventListener("click", () => {
  if (state.detailItem) {
    downloadAndApplyRemote(state.detailItem, true);
    closeModal("detailModal");
  }
});
document.getElementById("btnDetailSaveOnly").addEventListener("click", () => {
  if (state.detailItem) {
    downloadAndApplyRemote(state.detailItem, false);
    closeModal("detailModal");
  }
});

function downloadAndApplyRemote(item, apply) {
  post({
    action: "downloadAndApplyRemote",
    source: item.source || "Web",
    detailUrl: item.detailUrl || "",
    downloadUrl: item.downloadUrl || "",
    previewVideoUrl: item.previewVideoUrl || "",
    title: item.title || "Wallpaper",
    apply,
  });
}

// Explore View
document.querySelectorAll("[data-explore-cat]").forEach((btn) => {
  btn.addEventListener("click", () => {
    state.exploreCategory = btn.dataset.exploreCat;
    state.exploreQuery = "";
    document.getElementById("exploreSearchInput").value = "";
    document.querySelectorAll("#topicChips .chip").forEach((c) => c.classList.toggle("active", c.dataset.cat === state.exploreCategory));
    switchView("explore", true);
    loadExploreFeed();
  });
});

document.querySelectorAll("#sourceChips .chip").forEach((chip) => {
  chip.addEventListener("click", () => {
    document.querySelectorAll("#sourceChips .chip").forEach((c) => c.classList.remove("active"));
    chip.classList.add("active");
    state.exploreSource = chip.dataset.source;
    loadExploreFeed();
  });
});

document.querySelectorAll("#topicChips .chip").forEach((chip) => {
  chip.addEventListener("click", () => {
    document.querySelectorAll("#topicChips .chip").forEach((c) => c.classList.remove("active"));
    chip.classList.add("active");
    state.exploreCategory = chip.dataset.cat;
    state.exploreQuery = "";
    document.getElementById("exploreSearchInput").value = "";
    loadExploreFeed();
  });
});

document.querySelectorAll("#resChips .chip").forEach((chip) => {
  chip.addEventListener("click", () => {
    document.querySelectorAll("#resChips .chip").forEach((c) => c.classList.remove("active"));
    chip.classList.add("active");
    state.exploreRes = chip.dataset.res;
    renderExploreGrid();
  });
});

document.getElementById("btnExploreSearch").addEventListener("click", () => {
  state.exploreQuery = document.getElementById("exploreSearchInput").value.trim();
  loadExploreFeed();
});
document.getElementById("exploreSearchInput").addEventListener("keydown", (e) => {
  if (e.key === "Enter") {
    state.exploreQuery = e.target.value.trim();
    loadExploreFeed();
  }
});

function matchesResolutionFilter(item) {
  if (state.exploreRes === "all") return true;
  const m = /(\d+)x(\d+)/.exec(item.resolution || "");
  if (!m) return state.exploreRes === "hd";
  const w = Number(m[1]);
  const h = Number(m[2]);
  if (state.exploreRes === "4k") return w >= 3840;
  if (state.exploreRes === "uw") return w / Math.max(h, 1) >= 2.0;
  if (state.exploreRes === "hd") return w < 3840;
  return true;
}

function renderExploreGrid() {
  const grid = document.getElementById("exploreGrid");
  const statusBar = document.getElementById("exploreStatusBar");
  const filtered = state.exploreItems.filter(matchesResolutionFilter);
  cardLists["exploreGrid"] = filtered;

  if (state.exploreQuery) {
    statusBar.classList.remove("hidden");
    statusBar.innerHTML = `
      <span>Showing <strong>${filtered.length}</strong> match${filtered.length === 1 ? "" : "es"} for <strong>"${escapeHtml(state.exploreQuery)}"</strong></span>
      <button class="chip" id="btnClearSearch">Clear Search</button>
    `;
    document.getElementById("btnClearSearch").addEventListener("click", () => {
      state.exploreQuery = "";
      document.getElementById("exploreSearchInput").value = "";
      loadExploreFeed();
    });
  } else {
    statusBar.classList.add("hidden");
  }

  if (!filtered.length) {
    grid.innerHTML = `<div style="grid-column: 1/-1; padding: 36px 0; text-align:center;">
      <p class="section-sub">No matching wallpapers found${state.exploreQuery ? ` for "${escapeHtml(state.exploreQuery)}"` : ""}. Try another keyword or resolution filter.</p>
    </div>`;
    return;
  }

  grid.innerHTML = filtered.map((it, i) => buildRemoteCardHtml(it, i, "exploreGrid")).join("");
  wireCardInteractions(grid);
  renderExplorePagination(filtered.length);
}

function mergeUniqueExploreItems(newItems) {
  const seen = new Set(
    state.exploreItems.map((it) => `${(it.source || "").toLowerCase()}|${it.detailUrl || it.id || it.title}`)
  );
  let added = 0;
  for (const it of newItems || []) {
    const key = `${(it.source || "").toLowerCase()}|${it.detailUrl || it.id || it.title}`;
    if (!seen.has(key)) {
      seen.add(key);
      state.exploreItems.push(it);
      added++;
    }
  }
  return added;
}

function renderExplorePagination(visibleCount) {
  const wrap = document.getElementById("explorePagination");
  const meta = document.getElementById("explorePageMeta");
  const btn = document.getElementById("btnLoadMore");
  if (!wrap || !meta || !btn) return;

  if (!state.exploreItems.length) {
    wrap.classList.add("hidden");
    return;
  }

  wrap.classList.remove("hidden");
  const pagesLabel = state.explorePagesLoaded <= 1 ? "Page 1" : `Pages 1–${state.explorePagesLoaded}`;
  meta.textContent = `Showing ${visibleCount} wallpaper${visibleCount === 1 ? "" : "s"} (${pagesLabel})`;

  if (!state.exploreHasMore) {
    btn.disabled = true;
    btn.textContent = "All available pages loaded";
  } else if (state.exploreLoadingMore) {
    btn.disabled = true;
    btn.textContent = "Loading next pages...";
  } else {
    btn.disabled = false;
    btn.textContent = "Load More Wallpapers";
  }
}

async function loadExploreFeed() {
  const statusBar = document.getElementById("exploreStatusBar");
  const pagWrap = document.getElementById("explorePagination");
  if (pagWrap) pagWrap.classList.add("hidden");

  const version = ++state.exploreFeedVersion;
  state.exploreItems = [];
  state.exploreNextPage = 1;
  state.explorePagesLoaded = 0;
  state.exploreHasMore = true;
  state.exploreLoadingMore = false;

  if (state.exploreQuery) {
    statusBar.classList.remove("hidden");
    statusBar.innerHTML = `<span>Searching across live wallpaper catalogs for <strong>"${escapeHtml(state.exploreQuery)}"</strong>...</span>`;
  } else {
    statusBar.classList.add("hidden");
  }
  renderSkeletonTrack("exploreGrid", 12);

  if (state.exploreSource === "pexels" || state.exploreSource === "pixabay") {
    await loadStockApiIntoExplore(state.exploreSource, 1, version, false);
    return;
  }

  const initialPages = 3;
  fetchNativeFeed(
    state.exploreSource,
    state.exploreCategory,
    state.exploreQuery,
    (items) => {
      if (version !== state.exploreFeedVersion) return;
      state.exploreItems = items || [];
      state.explorePagesLoaded = initialPages;
      state.exploreNextPage = initialPages + 1;
      state.exploreHasMore = (items || []).length > 0;
      renderExploreGrid();
    },
    1,
    initialPages
  );
}

async function loadMoreExplore() {
  if (state.exploreLoadingMore || !state.exploreHasMore) return;
  const version = state.exploreFeedVersion;
  state.exploreLoadingMore = true;
  renderExplorePagination(cardLists["exploreGrid"] ? cardLists["exploreGrid"].length : state.exploreItems.length);

  if (state.exploreSource === "pexels" || state.exploreSource === "pixabay") {
    await loadStockApiIntoExplore(state.exploreSource, state.exploreNextPage, version, true);
    return;
  }

  const batchPages = 2;
  const startPage = state.exploreNextPage;
  fetchNativeFeed(
    state.exploreSource,
    state.exploreCategory,
    state.exploreQuery,
    (items) => {
      if (version !== state.exploreFeedVersion) return;
      state.exploreLoadingMore = false;
      const added = mergeUniqueExploreItems(items);
      state.explorePagesLoaded = startPage + batchPages - 1;
      state.exploreNextPage = startPage + batchPages;
      if (added === 0) state.exploreHasMore = false;
      renderExploreGrid();
    },
    startPage,
    batchPages
  );
}

document.getElementById("btnLoadMore").addEventListener("click", loadMoreExplore);
document.querySelector(".viewport").addEventListener("scroll", (e) => {
  if (state.view !== "explore" || state.exploreLoadingMore || !state.exploreHasMore) return;
  const vp = e.currentTarget;
  if (vp.scrollTop + vp.clientHeight >= vp.scrollHeight - 280) {
    loadMoreExplore();
  }
});

async function loadStockApiIntoExplore(provider, page = 1, version = state.exploreFeedVersion, append = false) {
  const grid = document.getElementById("exploreGrid");
  const q = encodeURIComponent(state.exploreQuery || state.exploreCategory || "nature");
  try {
    let items = [];
    if (provider === "pexels") {
      const key = (state.config.pexelsApiKey || "").trim();
      if (!key) {
        state.exploreLoadingMore = false;
        grid.innerHTML = `<p class="section-sub">Add a free Pexels API key in Settings (gear icon) to browse Pexels directly, or switch to MotionBGs / DesktopHut / MoeWalls (no key needed).</p>`;
        return;
      }
      const res = await fetch(`https://api.pexels.com/videos/search?query=${q}&per_page=36&page=${page}`, { headers: { Authorization: key } });
      const json = await res.json();
      items = (json.videos || []).map((v) => {
        const files = (v.video_files || []).sort((a, b) => (b.width || 0) - (a.width || 0));
        const best = files.find((f) => f.width <= 3840) || files[0] || {};
        const pv = files.find((f) => f.width <= 960) || best;
        return {
          id: "px_" + v.id,
          title: (v.user && v.user.name ? v.user.name + " " : "Pexels ") + "#" + v.id,
          source: "Pexels",
          category: state.exploreQuery || state.exploreCategory,
          resolution: best.width ? `${best.width}x${best.height}` : "HD",
          thumbUrl: v.image,
          previewVideoUrl: pv.link || "",
          downloadUrl: best.link || "",
          detailUrl: "",
        };
      });
    } else {
      const key = (state.config.pixabayApiKey || "").trim();
      if (!key) {
        state.exploreLoadingMore = false;
        grid.innerHTML = `<p class="section-sub">Add a free Pixabay API key in Settings (gear icon) to browse Pixabay directly, or switch to MotionBGs / DesktopHut / MoeWalls (no key needed).</p>`;
        return;
      }
      const res = await fetch(`https://pixabay.com/api/videos/?key=${encodeURIComponent(key)}&q=${q}&per_page=36&page=${page}`);
      const json = await res.json();
      items = (json.hits || []).map((h) => {
        const lg = (h.videos && (h.videos.large || h.videos.medium)) || {};
        const sm = (h.videos && (h.videos.small || lg)) || {};
        return {
          id: "pb_" + h.id,
          title: h.tags || "Pixabay #" + h.id,
          source: "Pixabay",
          category: state.exploreQuery || state.exploreCategory,
          resolution: lg.width ? `${lg.width}x${lg.height}` : "HD",
          thumbUrl: h.videos && h.videos.tiny ? h.videos.tiny.thumbnail : "",
          previewVideoUrl: sm.url || "",
          downloadUrl: lg.url || "",
          detailUrl: "",
        };
      });
    }
    if (version !== state.exploreFeedVersion) return;
    state.exploreLoadingMore = false;
    if (append) {
      const added = mergeUniqueExploreItems(items);
      if (added === 0) state.exploreHasMore = false;
    } else {
      state.exploreItems = items;
      state.exploreHasMore = items.length > 0;
    }
    state.explorePagesLoaded = page;
    state.exploreNextPage = page + 1;
    renderExploreGrid();
  } catch (err) {
    state.exploreLoadingMore = false;
    if (!append) {
      grid.innerHTML = `<p class="section-sub">API error: ${escapeHtml(err.message)}</p>`;
    } else {
      renderExplorePagination(cardLists["exploreGrid"] ? cardLists["exploreGrid"].length : state.exploreItems.length);
    }
  }
}

// My Media View
document.querySelectorAll("#mediaFilterChips .chip").forEach((c) => {
  c.addEventListener("click", () => {
    document.querySelectorAll("#mediaFilterChips .chip").forEach((x) => x.classList.remove("active"));
    c.classList.add("active");
    state.mediaFilter = c.dataset.mfilter;
    renderMyMedia();
  });
});
document.getElementById("mediaSearchInput").addEventListener("input", (e) => {
  state.mediaSearch = e.target.value.toLowerCase();
  renderMyMedia();
});
document.getElementById("btnMediaImport").addEventListener("click", () => post({ action: "importLocalFiles" }));
document.getElementById("btnSheetImportLocal").addEventListener("click", () => {
  closeModal("importModal");
  post({ action: "importLocalFiles" });
});
document.getElementById("btnOpenMlwSite").addEventListener("click", () => {
  post({ action: "openExternalUrl", url: "https://mylivewallpapers.com/" });
});
document.getElementById("btnMediaFolder").addEventListener("click", () => post({ action: "openWallpapersFolder" }));
document.getElementById("btnDownloadUrl").addEventListener("click", () => {
  const url = document.getElementById("directUrlInput").value.trim();
  const title = document.getElementById("directTitleInput").value.trim();
  if (!url) return;
  post({ action: "downloadUrl", url, title, apply: true });
  closeModal("importModal");
});

function renderMyMedia() {
  const grid = document.getElementById("mediaGrid");
  const activePath = (state.config.globalWallpaperPath || "").toLowerCase();
  const filtered = state.library.filter((it) => {
    if (state.mediaFilter === "favorites" && !it.favorite) return false;
    if (state.mediaFilter === "downloaded" && it.category !== "Downloaded") return false;
    if (state.mediaFilter === "custom" && it.category !== "Custom") return false;
    if (state.mediaSearch && !it.title.toLowerCase().includes(state.mediaSearch)) return false;
    return true;
  });

  if (!filtered.length) {
    grid.innerHTML = `<p class="section-sub">No local wallpapers yet. Download any wallpaper from Home/Explore or click <strong>+ Custom / .zip / .mlw</strong>.</p>`;
    return;
  }

  grid.innerHTML = filtered
    .map((it) => {
      const isActive = it.filePath && it.filePath.toLowerCase() === activePath;
      return `
      <div class="w-card ${isActive ? "active-wp" : ""}" data-local-apply="${escapeHtml(it.filePath)}">
        ${it.previewUrl ? `<video src="${escapeHtml(it.previewUrl)}" muted loop preload="metadata" playsinline style="opacity:1"></video>` : ""}
        <div class="w-card-grad"></div>
        <div class="w-card-top">
          <span class="w-pill ${isActive ? "active-tag" : ""}">${isActive ? "Active" : escapeHtml(it.sourceSite || "Local")}</span>
          <div style="display:flex;gap:4px">
            <button class="w-pill" data-fav="${escapeHtml(it.id)}" style="cursor:pointer">${it.favorite ? "★" : "☆"}</button>
            <button class="w-pill" data-del="${escapeHtml(it.id)}" style="cursor:pointer">✕</button>
          </div>
        </div>
        <div class="w-card-bottom">
          <div style="min-width:0">
            <div class="w-card-title">${escapeHtml(it.title)}</div>
            <div class="w-card-sub">${escapeHtml(it.category)} ${it.fileSizeBytes ? "• " + formatBytes(it.fileSizeBytes) : ""}</div>
          </div>
          <button class="w-card-quick">Apply</button>
        </div>
      </div>`;
    })
    .join("");

  grid.querySelectorAll(".w-card").forEach((card) => {
    const vid = card.querySelector("video");
    if (vid) {
      card.addEventListener("mouseenter", () => vid.play().catch(() => {}));
      card.addEventListener("mouseleave", () => { vid.pause(); vid.currentTime = 0; });
    }
    card.addEventListener("click", (e) => {
      if (e.target.closest("[data-fav]") || e.target.closest("[data-del]")) return;
      post({ action: "applyWallpaper", path: card.dataset.localApply, monitor: state.selectedMonitor });
    });
  });
  grid.querySelectorAll("[data-fav]").forEach((b) => {
    b.addEventListener("click", (e) => { e.stopPropagation(); post({ action: "toggleFavorite", id: b.dataset.fav }); });
  });
  grid.querySelectorAll("[data-del]").forEach((b) => {
    b.addEventListener("click", (e) => { e.stopPropagation(); post({ action: "deleteWallpaper", id: b.dataset.del, deleteFile: false }); });
  });
}

// Settings & Playback bindings
function collectAndSaveSettings() {
  post({
    action: "saveSettings",
    config: {
      syncMonitors: document.getElementById("chkSyncMonitors").checked,
      fitMode: document.getElementById("selFitMode").value,
      playbackRate: Number(document.getElementById("rngSpeed").value),
      volume: Number(document.getElementById("rngVolume").value) / 100.0,
      muted: document.getElementById("chkMuted").checked,
      dimPercent: Number(document.getElementById("rngDim").value),
      pauseOnFullscreen: document.getElementById("chkPauseFullscreen").checked,
      pauseOnMaximized: document.getElementById("chkPauseMaximized").checked,
      pauseOnBattery: document.getElementById("chkPauseBattery").checked,
      pauseOnLock: document.getElementById("chkPauseLock").checked,
      syncLockScreen: document.getElementById("chkSyncLockScreen").checked,
      autoStart: document.getElementById("chkAutoStart").checked,
      pexelsApiKey: document.getElementById("inpPexelsKey").value.trim(),
      pixabayApiKey: document.getElementById("inpPixabayKey").value.trim(),
    },
  });
}

["chkSyncMonitors", "selFitMode", "chkMuted", "chkPauseFullscreen", "chkPauseMaximized", "chkPauseBattery", "chkPauseLock", "chkSyncLockScreen", "chkAutoStart"].forEach((id) => {
  document.getElementById(id).addEventListener("change", collectAndSaveSettings);
});
document.getElementById("rngSpeed").addEventListener("input", (e) => {
  document.getElementById("lblSpeed").textContent = Number(e.target.value).toFixed(2) + "x";
});
document.getElementById("rngSpeed").addEventListener("change", collectAndSaveSettings);
document.getElementById("rngDim").addEventListener("input", (e) => {
  document.getElementById("lblDim").textContent = e.target.value + "%";
});
document.getElementById("rngDim").addEventListener("change", collectAndSaveSettings);
document.getElementById("rngVolume").addEventListener("input", (e) => {
  document.getElementById("lblVolume").textContent = e.target.value + "%";
});
document.getElementById("rngVolume").addEventListener("change", collectAndSaveSettings);
document.getElementById("btnSaveSettings").addEventListener("click", () => {
  collectAndSaveSettings();
  closeModal("settingsModal");
});

function renderConfig() {
  const c = state.config || {};
  document.getElementById("chkSyncMonitors").checked = c.syncMonitors !== false;
  document.getElementById("selFitMode").value = c.fitMode || "Fill";
  const rate = c.playbackRate || 1.0;
  document.getElementById("rngSpeed").value = rate;
  document.getElementById("lblSpeed").textContent = Number(rate).toFixed(2) + "x";
  const dim = c.dimPercent || 0;
  document.getElementById("rngDim").value = dim;
  document.getElementById("lblDim").textContent = dim + "%";
  const vol = Math.round((c.volume || 0) * 100);
  document.getElementById("rngVolume").value = vol;
  document.getElementById("lblVolume").textContent = vol + "%";
  document.getElementById("chkMuted").checked = c.muted !== false;
  document.getElementById("chkPauseFullscreen").checked = c.pauseOnFullscreen !== false;
  document.getElementById("chkPauseMaximized").checked = !!c.pauseOnMaximized;
  document.getElementById("chkPauseBattery").checked = c.pauseOnBattery !== false;
  document.getElementById("chkPauseLock").checked = c.pauseOnLock !== false;
  document.getElementById("chkSyncLockScreen").checked = c.syncLockScreen !== false;
  document.getElementById("chkAutoStart").checked = !!c.autoStart;
  document.getElementById("inpPexelsKey").value = c.pexelsApiKey || "";
  document.getElementById("inpPixabayKey").value = c.pixabayApiKey || "";
}

function renderEngineStatus() {
  const st = state.engineStatus || {};
  const online = !!st.ok;
  const dot = document.getElementById("statusDot");
  const label = document.getElementById("statusLabel");
  const btnStart = document.getElementById("btnStartEngine");

  if (!online) {
    dot.className = "status-dot offline" + (state.engineStarting ? " starting" : "");
    label.textContent = state.engineStarting ? "Starting Engine..." : "Engine Offline • Click to Start";
    btnStart.classList.remove("hidden");
    document.getElementById("statRam").textContent = "-- MB";
    document.getElementById("statCpu").textContent = "--%";
    document.getElementById("statState").textContent = "Offline";
    return;
  }

  state.engineStarting = false;
  btnStart.classList.add("hidden");
  const paused = !!st.userPaused || !!st.autoPaused;
  const ramMb = st.privateMb ?? st.memoryMb ?? "--";
  dot.className = "status-dot " + (paused ? "paused" : "");
  label.textContent = `${paused ? "Paused" : "Playing"} • ${ramMb} MB`;

  document.getElementById("statEngine").textContent = st.engine || "rust-mf-dx11";
  document.getElementById("statRam").textContent = `${ramMb} MB`;
  document.getElementById("statCpu").textContent = (st.cpuPercent ?? "--") + "%";
  document.getElementById("statState").textContent = paused ? (st.autoPauseReason || "Paused") : "Playing";

  const mons = st.monitors || [];
  const monList = document.getElementById("monitorList");
  if (mons.length) {
    monList.innerHTML = mons
      .map(
        (m, i) => `
      <div class="monitor-card ${state.selectedMonitor === m.deviceName ? "selected" : ""}" data-mon="${escapeHtml(m.deviceName)}">
        <div style="font-weight:600">Display ${i + 1} ${m.isPrimary ? "(Primary)" : ""}</div>
        <div class="section-sub">${m.width} &times; ${m.height}</div>
      </div>`
      )
      .join("");
    monList.querySelectorAll("[data-mon]").forEach((el) => {
      el.addEventListener("click", () => {
        state.selectedMonitor = state.selectedMonitor === el.dataset.mon ? "" : el.dataset.mon;
        renderEngineStatus();
      });
    });
  }
}

function showDownloadToast(d) {
  const toast = document.getElementById("downloadToast");
  toast.classList.remove("hidden");
  if (d.state === "in_progress") {
    const pct = d.total > 0 ? ` (${Math.round((d.received / d.total) * 100)}%)` : ` (${formatBytes(d.received)})`;
    toast.innerHTML = `<div><strong>Downloading</strong><div class="section-sub">${escapeHtml(d.fileName)}${pct}</div></div>`;
  } else if (d.state === "completed") {
    toast.innerHTML = `
      <div><strong>Applied &amp; Saved</strong><div class="section-sub">${escapeHtml(d.fileName)}</div></div>
      <button class="hero-btn primary" id="btnToastOk">Done</button>
    `;
    document.getElementById("btnToastOk").addEventListener("click", () => toast.classList.add("hidden"));
    setTimeout(() => toast.classList.add("hidden"), 5000);
  } else {
    const title = d.title || "Download failed";
    toast.innerHTML = `<div><strong>${escapeHtml(title)}</strong><div class="section-sub">${escapeHtml(d.error || d.fileName)}</div></div>`;
    setTimeout(() => toast.classList.add("hidden"), 7000);
  }
}

if (window.chrome && window.chrome.webview) {
  window.chrome.webview.addEventListener("message", (event) => {
    const { type, data } = event.data || {};
    if (type === "library") {
      state.library = (data && data.items) || [];
      renderMyMedia();
    } else if (type === "config") {
      state.config = data || {};
      renderConfig();
      renderMyMedia();
    } else if (type === "engineStatus") {
      state.engineStatus = data || {};
      renderEngineStatus();
    } else if (type === "feedResult" && data && data.requestId) {
      const cb = state.pendingRequests[data.requestId];
      if (cb) {
        delete state.pendingRequests[data.requestId];
        cb(data.items || []);
      }
    } else if (type === "detailResolved" && data && data.requestId) {
      const cb = state.pendingRequests[data.requestId];
      if (cb) {
        delete state.pendingRequests[data.requestId];
        cb(data);
      }
    } else if (type === "downloadProgress") {
      showDownloadToast(data);
    } else if (type === "engineError") {
      state.engineStarting = false;
      renderEngineStatus();
      showDownloadToast({ state: "failed", title: (data && data.title) || "Engine Error", fileName: "Error", error: (data && data.message) || "Failed to start engine" });
    }
  });
}

post({ action: "getState" });
loadHomeShelves();
