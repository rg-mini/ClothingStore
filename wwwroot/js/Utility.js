// Reusable +/- quantity selector.
class QuantitySelector {
    constructor(root) {
        this.root = root;
        this.input = root.querySelector('.quantity-input');
        this.minusBtn = root.querySelector('.quantity-minus');
        this.plusBtn = root.querySelector('.quantity-plus');
        this.form = root.closest('form');
        this.autoSubmit = root.dataset.autoSubmit !== 'false'; // defaults to true (Cart page behavior unchanged)

        if (!this.input || !this.minusBtn || !this.plusBtn) return;

        this.minusBtn.addEventListener('click', () => this.decrement());
        this.plusBtn.addEventListener('click', () => this.increment());
    }

    getMax() {
        const max = parseInt(this.root.dataset.max, 10);
        return Number.isFinite(max) && max >= 1 ? max : null;   // missing, 0 or invalid = no cap
    }

    getValue() {
        const val = parseInt(this.input.value, 10);
        return isNaN(val) ? 1 : val;
    }

    setValue(val) {
        const max = this.getMax();
        if (val < 1) val = 1;
        if (max !== null && val > max) val = max;
        this.input.value = val;
        if (this.autoSubmit) this.submitForm();
    }

    increment() { this.setValue(this.getValue() + 1); }
    decrement() { this.setValue(this.getValue() - 1); }

    submitForm() {
        if (this.form) {
            this.form.requestSubmit ? this.form.requestSubmit() : this.form.submit();
        }
    }

    static initAll() {
        document.querySelectorAll('.quantity-selector').forEach((el) => {
            if (!el.dataset.qsInitialized) {
                new QuantitySelector(el);
                el.dataset.qsInitialized = 'true';
            }
        });
    }
}

document.addEventListener('DOMContentLoaded', () => QuantitySelector.initAll());


// Shared helpers for AJAX calls to cart/wishlist endpoints.
function getAntiForgeryToken() {
    const el = document.querySelector('#antiforgeryForm input[name="__RequestVerificationToken"]');
    return el ? el.value : '';
}

async function postJson(url, data) {
    const response = await fetch(url, {
        method: 'POST',
        headers: {
            'Content-Type': 'application/x-www-form-urlencoded',
            'RequestVerificationToken': getAntiForgeryToken()
        },
        body: new URLSearchParams(data)
    });

    if (response.url.includes('/Account/Login')) {
        window.location.href = response.url;
        return null;
    }

    return response.json();
}
// Small reusable toast, used by wishlist and cart actions.
function showToast(message, variant = 'success') {
    const container = document.getElementById('globalToastContainer');
    if (!container) { return; }

    const toastEl = document.createElement('div');
    toastEl.className = `toast align-items-center text-bg-${variant} border-0`;
    toastEl.setAttribute('role', 'alert');
    toastEl.innerHTML = `
        <div class="d-flex">
            <div class="toast-body">${message}</div>
            <button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast"></button>
        </div>`;
    container.appendChild(toastEl);

    const toast = new bootstrap.Toast(toastEl, { delay: 1000 });
    toast.show();
    toastEl.addEventListener('hidden.bs.toast', () => toastEl.remove());
}

// Updates a wishlist button's icon/title/text to match its current state.
// Works for both the icon-only card button (data-variant="icon")
// and the full text+icon Details button (data-variant="full").
function updateWishlistButtonUI(btn, wishlisted) {
    const icon = btn.querySelector('i');
    const textEl = btn.querySelector('.btn-text');
    const variant = btn.dataset.variant || 'icon';

    btn.dataset.wishlisted = wishlisted ? 'true' : 'false';
    btn.title = wishlisted ? 'Remove from wishlist' : 'Add to wishlist';
    btn.setAttribute('aria-label', btn.title);

    if (variant === 'icon') {
        icon.className = wishlisted ? 'bi bi-heart-fill text-danger' : 'bi bi-heart';
    } else {
        icon.className = wishlisted ? 'bi bi-heart-fill' : 'bi bi-heart';
        btn.classList.toggle('btn-danger', wishlisted);
        btn.classList.toggle('text-white', wishlisted);
        btn.classList.toggle('btn-outline-danger', !wishlisted);
        if (textEl) textEl.textContent = wishlisted ? 'Added to Wishlist' : 'Add to Wishlist';
    }
}
// Reusable login-required modal.
function showLoginModal() {
    const returnUrl = encodeURIComponent(window.location.pathname + window.location.search);

    const loginBtn = document.getElementById('loginModalLoginBtn');
    const registerBtn = document.getElementById('loginModalRegisterBtn');

    if (loginBtn) loginBtn.href = `/Account/Login?returnUrl=${returnUrl}`;
    if (registerBtn) registerBtn.href = `/Account/Register?returnUrl=${returnUrl}`;

    const modalEl = document.getElementById('loginRequiredModal');
    if (modalEl && window.bootstrap) {
        const modal = new bootstrap.Modal(modalEl);
        modal.show();
    }
}


// Wishlist + quick add-to-cart button handling (single source of truth — auth-guarded).
document.addEventListener('click', async function (e) {
    const wishlistBtn = e.target.closest('.wishlist-btn');
    if (wishlistBtn) {
        if (!window.isAuthenticated) {
            showLoginModal();
            return;
        }

        // One request at a time per button: a second click while the first is in flight
        // would toggle the product straight back into the wishlist.
        if (wishlistBtn.dataset.busy === 'true') return;
        wishlistBtn.dataset.busy = 'true';

        try {
            const productId = wishlistBtn.dataset.productId;
            const result = await postJson('/Wishlist/Toggle', { productId });
            if (!result) return;

            updateWishlistButtonUI(wishlistBtn, result.wishlisted);
            showToast(result.wishlisted ? 'Added to wishlist' : 'Removed from wishlist');
            updateCartWishlistCounts();

            if (!result.wishlisted) removeFromWishlistPage(wishlistBtn);
        } catch (err) {
            console.error('Wishlist update failed:', err);
            showToast('Could not update your wishlist. Please try again.', 'danger');
        } finally {
            wishlistBtn.dataset.busy = 'false';
        }
        return;
    }
    const cartBtn = e.target.closest('.cart-quick-add-btn');
    if (cartBtn) {
        if (!window.isAuthenticated) {
            showLoginModal();
            return;
        }

        // One request at a time per button.
        if (cartBtn.dataset.busy === 'true') return;
        cartBtn.dataset.busy = 'true';

        try {
            const productId = cartBtn.dataset.productId;
            const icon = cartBtn.querySelector('i');

            const result = await postJson('/Cart/QuickAdd', { productId });
            if (!result) return;

            if (result.needsOptions) {
                // Needs a size / color: choose it in the popup, without leaving this page.
                if (typeof openQuickAddModal === 'function') openQuickAddModal(productId, result.redirectUrl);
                else if (result.redirectUrl) window.location.href = result.redirectUrl;
                return;
            }

            if (result.success) {
                icon.className = 'bi bi-check2';
                setTimeout(() => { icon.className = 'bi bi-cart-plus'; }, 1200);
                showToast(result.message || 'Added to cart successfully!');
                applyCartCount(result.cartCount);
            } else {
                showToast(result.message || 'Could not add to cart.', 'danger');
            }
        } catch (err) {
            console.error('Quick add failed:', err);
            showToast('Could not add to cart. Please try again.', 'danger');
        } finally {
            cartBtn.dataset.busy = 'false';
        }
    }
});


// Guards any full-page-post form marked data-requires-auth.
document.addEventListener('submit', function (e) {
    const form = e.target;
    if (form.matches('[data-requires-auth]') && !window.isAuthenticated) {
        e.preventDefault();
        showLoginModal();
    }
});
// Guards any <a> link marked data-requires-auth (e.g. navbar/sidebar Cart & Wishlist links)
// — shows the modal and cancels navigation if logged out.
document.addEventListener('click', function (e) {
    const link = e.target.closest('a[data-requires-auth]');
    if (link && !window.isAuthenticated) {
        e.preventDefault();
        showLoginModal();
    }
});

// Global navbar cart/wishlist count sync.
const MAX_BADGE_DISPLAY = 99;

function formatBadgeCount(count) {
    return count > MAX_BADGE_DISPLAY ? `${MAX_BADGE_DISPLAY}+` : String(count);
}

function setBadge(badgeEl, count) {
    if (!badgeEl) return;
    if (count > 0) {
        badgeEl.textContent = formatBadgeCount(count);
        badgeEl.classList.remove('d-none');
    } else {
        badgeEl.classList.add('d-none');
    }
}

async function updateCartWishlistCounts() {
    try {
        const response = await fetch('/Navbar/GetCounts', {
            headers: { 'X-Requested-With': 'XMLHttpRequest' }
        });
        if (!response.ok) return;

        const data = await response.json();
        setBadge(document.getElementById('navCartBadge'), data.cartCount);
        setBadge(document.getElementById('navWishlistBadge'), data.wishlistCount);
    } catch (err) {
        console.error('Failed to update navbar counts:', err);
    }
}

document.addEventListener('DOMContentLoaded', updateCartWishlistCounts);

// On the Wishlist page, a product that was just removed leaves the page straight away.
function removeFromWishlistPage(btn) {
    const grid = btn.closest('[data-wishlist-page]');
    if (!grid) return;   // not the Wishlist page: nothing to do

    btn.closest('.product-card-wrapper')?.remove();

    if (!grid.querySelector('.product-card-wrapper')) {
        document.getElementById('wishlistEmpty')?.classList.remove('d-none');
    }
}
//#region  #shopby

// Shop drill-down in the profile sidebar.
// Root: "Shop by Gender" + "Shop by Category". Then: departments > categories > sub-categories > products.
(function () {
    const panel = document.getElementById('shopMenuPanel');
    const listEl = document.getElementById('shopMenuList');
    const titleEl = document.getElementById('shopMenuTitle');
    const backBtn = document.getElementById('shopBackBtn');
    const openBtn = document.getElementById('openShopMenuBtn');
    const openBtnGuest = document.getElementById('openShopMenuBtnGuest');
    const closeBtn = document.getElementById('shopCloseBtn');

    if (!panel) return;

    // Level kinds: 'root' (the two sections), 'group' (Kids -> Boys/Girls), 'category' (categories, optionally for an audience)
    let levelStack = [{ kind: 'root', title: 'Shop' }];

    //function productsUrl(audience, categoryId) {
    //    const params = new URLSearchParams();
    //    if (audience) params.set('audience', audience);
    //    if (categoryId) params.set('categoryId', categoryId);
    //    const qs = params.toString();
    //    return '/Products' + (qs ? '?' + qs : '');
    //}
    function productsUrl(audience, categoryId, extraFilters = {}) {
        const params = new URLSearchParams();

        if (audience) params.set('audience', audience);
        if (categoryId) params.set('categoryId', categoryId);

        Object.entries(extraFilters).forEach(([key, value]) => {
            if (value !== null && value !== undefined) {
                params.set(key, value);
            }
        });

        const qs = params.toString();
        return '/Products' + (qs ? '?' + qs : '');
    }

    function addRow(label, hasChildren, onClick, extraClass) {
        const item = document.createElement('button');
        item.type = 'button';
        item.className = 'list-group-item list-group-item-action py-3 d-flex justify-content-between align-items-center border-0 bg-transparent w-100 text-start'
            + (extraClass ? ' ' + extraClass : '');

        const text = document.createElement('span');
        text.textContent = label;
        item.appendChild(text);

        if (hasChildren) {
            const chevron = document.createElement('i');
            chevron.className = 'bi bi-chevron-right';
            item.appendChild(chevron);
        }

        item.addEventListener('click', onClick);
        listEl.appendChild(item);
    }

    // Section title: plain text, no arrow, not clickable.
    function addHeading(text) {
        const heading = document.createElement('div');
        heading.className = 'shop-menu-heading';
        heading.setAttribute('role', 'heading');
        heading.setAttribute('aria-level', '3');
        heading.textContent = text;
        listEl.appendChild(heading);
    }

    function showMessage(text, cssClass) {
        listEl.innerHTML = '';
        const div = document.createElement('div');
        div.className = 'p-3 small ' + cssClass;
        div.textContent = text;
        listEl.appendChild(div);
    }

    async function fetchJson(url) {
        const response = await fetch(url);
        if (!response.ok) throw new Error('HTTP ' + response.status);
        return response.json();
    }

    function enter(level) {
        levelStack.push(level);
        loadLevel(level);
    }

    function enterDepartment(dept) {
        if (dept.type === 'group') {
            enter({ kind: 'group', key: dept.key, title: dept.name, allUrl: productsUrl(dept.key) });
        } else {
            enter({ kind: 'category', audience: dept.key, parentId: null, title: dept.name, allUrl: productsUrl(dept.key) });
        }
    }

    // A category row: opens its sub-categories if it has any, otherwise shows its products.
    function addCategoryRow(item, audience) {
        if (item.hasChildren) {
            addRow(item.name, true, () => enter({
                kind: 'category',
                audience: audience || null,
                parentId: item.id,
                title: item.name,
                allUrl: productsUrl(audience, item.id)
            }));
        } else {
            addRow(item.name, false, () => { window.location.href = productsUrl(audience, item.id); });
        }
    }

    function addMasterSection(title, items, filterName) {
        if (!items || items.length === 0) return;

        addHeading(title);

        items.forEach(item => {
            addRow(item.name, false, () => {
                window.location.href = productsUrl(
                    null,
                    null,
                    { [filterName]: item.id }
                );
            });
        });
    }

    //async function loadRoot() {
    //    const [departments, categories] = await Promise.allSettled([
    //        fetchJson('/CategoryNav/GetDepartments'),
    //        fetchJson('/CategoryNav/GetCategories')
    //    ]);

    //    // One section can fail without hiding the other.
    //    if (departments.status === 'rejected' && categories.status === 'rejected') {
    //        showMessage('Failed to load.', 'text-danger');
    //        return;
    //    }

    //    const genderItems = departments.status === 'fulfilled' ? departments.value : [];
    //    const categoryItems = categories.status === 'fulfilled' ? categories.value : [];

    //    listEl.innerHTML = '';

    //    if (genderItems.length === 0 && categoryItems.length === 0) {
    //        const empty = document.createElement('div');
    //        empty.className = 'p-3 small text-muted';
    //        empty.textContent = 'No products available yet.';
    //        listEl.appendChild(empty);
    //        return;
    //    }

    //    if (genderItems.length > 0) {
    //        addHeading('Shop by Gender');
    //        genderItems.forEach(dept => addRow(dept.name, true, () => enterDepartment(dept)));
    //    }

    //    if (categoryItems.length > 0) {
    //        addHeading('Shop by Category');
    //        categoryItems.forEach(item => addCategoryRow(item, null));
    //    }
    //}

    async function loadRoot() {
        const results = await Promise.allSettled([
            fetchJson('/CategoryNav/GetDepartments'),
            fetchJson('/CategoryNav/GetCategories'),
            fetchJson('/CategoryNav/GetFabrics'),
            fetchJson('/CategoryNav/GetPatterns'),
            fetchJson('/CategoryNav/GetStyles'),
            fetchJson('/CategoryNav/GetFits')
        ]);

        const [
            departments,
            categories,
            fabrics,
            patterns,
            styles,
            fits
        ] = results.map(result =>
            result.status === 'fulfilled' ? result.value : []
        );

        const allFailed = results.every(result =>
            result.status === 'rejected'
        );

        if (allFailed) {
            showMessage('Failed to load.', 'text-danger');
            return;
        }

        listEl.innerHTML = '';

        const hasItems =
            departments.length ||
            categories.length ||
            fabrics.length ||
            patterns.length ||
            styles.length ||
            fits.length;

        if (!hasItems) {
            const empty = document.createElement('div');
            empty.className = 'p-3 small text-muted';
            empty.textContent = 'No products available yet.';
            listEl.appendChild(empty);
            return;
        }

        // Shop by Gender
        if (departments.length > 0) {
            addHeading('Shop by Gender');

            departments.forEach(dept => {
                addRow(dept.name, true, () => enterDepartment(dept));
            });
        }

        // Shop by Category
        if (categories.length > 0) {
            addHeading('Shop by Category');

            categories.forEach(item => {
                addCategoryRow(item, null);
            });
        }

        // Shop by Fabric
        addMasterSection('Shop by Fabric', fabrics, 'fabricId');

        // Shop by Pattern
        addMasterSection('Shop by Pattern', patterns, 'patternId');

        // Shop by Style
        addMasterSection('Shop by Style', styles, 'styleId');

        // Shop by Fit
        addMasterSection('Shop by Fit', fits, 'fitId');
    }

    async function loadLevel(level) {
        titleEl.textContent = level.title;
        showMessage('Loading...', 'text-muted');

        try {
            if (level.kind === 'root') {
                await loadRoot();
                return;
            }

            let url;
            if (level.kind === 'group') {
                url = '/CategoryNav/GetDepartments?group=' + encodeURIComponent(level.key);
            } else {
                const params = new URLSearchParams();
                if (level.audience) params.set('audience', level.audience);
                if (level.parentId) params.set('parentId', level.parentId);
                url = '/CategoryNav/GetCategories?' + params.toString();
            }

            const items = await fetchJson(url);
            listEl.innerHTML = '';

            if (level.allUrl) {
                addRow('All ' + level.title, false, () => { window.location.href = level.allUrl; }, 'fw-semibold');
            }

            if (items.length === 0) {
                const empty = document.createElement('div');
                empty.className = 'p-3 small text-muted';
                empty.textContent = 'Nothing to show here yet.';
                listEl.appendChild(empty);
                return;
            }

            items.forEach(item => {
                if (level.kind === 'group') {
                    addRow(item.name, true, () => enterDepartment(item));
                } else {
                    addCategoryRow(item, level.audience);
                }
            });
        } catch (err) {
            showMessage('Failed to load.', 'text-danger');
            console.error('Shop menu load failed:', err);
        }
    }

    function openShopPanel() {
        levelStack = [{ kind: 'root', title: 'Shop' }];
        panel.classList.remove('d-none');
        panel.classList.add('d-flex');
        loadLevel(levelStack[0]);
    }

    function closeShopPanel() {
        panel.classList.add('d-none');
        panel.classList.remove('d-flex');
    }

    if (openBtn) openBtn.addEventListener('click', openShopPanel);
    if (openBtnGuest) openBtnGuest.addEventListener('click', openShopPanel);
    if (closeBtn) closeBtn.addEventListener('click', closeShopPanel);

    if (backBtn) {
        backBtn.addEventListener('click', () => {
            if (levelStack.length <= 1) {
                closeShopPanel();
                return;
            }
            levelStack.pop();
            loadLevel(levelStack[levelStack.length - 1]);
        });
    }
})();

// Navbar "Categories" opens the profile sidebar directly on its Shop menu.
document.addEventListener('click', function (e) {
    if (!e.target.closest('[data-open-shop-menu]')) return;

    const sidebar = document.getElementById('profileSidebar');
    if (!sidebar || !window.bootstrap) return;

    bootstrap.Offcanvas.getOrCreateInstance(sidebar).show();
    (document.getElementById('openShopMenuBtn') || document.getElementById('openShopMenuBtnGuest'))?.click();
});

// Marks the sidebar link that matches the current page as active.
document.addEventListener('DOMContentLoaded', function () {
    const clean = p => p.replace(/\/+$/, '').toLowerCase() || '/';
    const here = clean(window.location.pathname);

    document.querySelectorAll('#profileSidebar a.list-group-item[href]').forEach(a => {
        if (clean(new URL(a.href, window.location.origin).pathname) === here) {
            a.classList.add('active');
            a.setAttribute('aria-current', 'page');
        }
    });
});

// On phones: close the slide-down menu before opening the account sidebar or the Shop menu from it.
document.addEventListener('click', function (e) {
    if (!e.target.closest('[data-close-nav], [data-open-shop-menu]')) return;
    const nav = document.getElementById('mainNav');
    if (nav && nav.classList.contains('show') && window.bootstrap) {
        bootstrap.Collapse.getOrCreateInstance(nav, { toggle: false }).hide();
    }
});

// Focus the search box when the phone search bar opens.
document.getElementById('mobileSearch')?.addEventListener('shown.bs.collapse', function () {
    document.getElementById('mobileSearchInput')?.focus();
});

// Success and info messages fade out after 10 seconds. Errors and warnings stay until dismissed.
document.addEventListener('DOMContentLoaded', function () {
    document.querySelectorAll('.alert-success, .alert-info').forEach(function (alertEl) {
        if (alertEl.closest('[data-keep-alert]')) return;   // opt out with data-keep-alert on a wrapper

        setTimeout(function () {
            if (!alertEl.isConnected) return;

            if (window.bootstrap && alertEl.classList.contains('alert-dismissible')) {
                bootstrap.Alert.getOrCreateInstance(alertEl).close();   // uses the existing fade
                return;
            }

            alertEl.style.transition = 'opacity .4s ease';
            alertEl.style.opacity = '0';
            setTimeout(function () { alertEl.remove(); }, 450);
        }, 10000);
    });
});
//#endregion


// Updates the navbar cart badge from a count the server just returned (falls back to asking the server).
function applyCartCount(count) {
    if (typeof count === 'number') setBadge(document.getElementById('navCartBadge'), count);
    else updateCartWishlistCounts();
}

// ---------- Quick Add to Cart popup ----------
(function () {
    const modalEl = document.getElementById('quickAddModal');
    if (!modalEl || !window.bootstrap) return;

    const form = document.getElementById('quickAddForm');
    const loadingEl = document.getElementById('quickAddLoading');
    const contentEl = document.getElementById('quickAddContent');
    const nameEl = document.getElementById('quickAddName');
    const priceEl = document.getElementById('quickAddPrice');
    const imageEl = document.getElementById('quickAddImage');
    const errorEl = document.getElementById('quickAddError');
    const sizeGroup = document.getElementById('quickAddSizeGroup');
    const sizeList = document.getElementById('quickAddSizes');
    const sizeLabel = document.getElementById('quickAddSizeLabel');
    const colorGroup = document.getElementById('quickAddColorGroup');
    const colorList = document.getElementById('quickAddColors');
    const colorLabel = document.getElementById('quickAddColorLabel');
    const hintEl = document.getElementById('quickAddHint');
    const clearBtn = document.getElementById('quickAddClear');
    const stockEl = document.getElementById('quickAddStock');
    const qtyRoot = form.querySelector('.quantity-selector');
    const qtyInput = document.getElementById('quickAddQty');
    const submitBtn = document.getElementById('quickAddSubmit');

    const hexPattern = /^#[0-9A-Fa-f]{6}$/;
    let data = null;        // what the server said about the product
    let requestSeq = 0;     // ignores answers that arrive after the popup was closed or reopened
    let busy = false;

    const sizeRadios = () => Array.from(sizeList.querySelectorAll('.qa-size-radio'));
    const colorRadios = () => Array.from(colorList.querySelectorAll('.qa-color-radio'));
    const chosen = radios => radios.find(r => r.checked) || null;
    const idOf = radio => radio ? parseInt(radio.value, 10) : null;
    const findVariant = (sizeId, colorId) => data.variants.find(v => v.sizeId === sizeId && v.colorId === colorId) || null;

    // Is this size / color buyable, given what is already chosen?
    const sizeHasStock = (sizeId, colorId) => data.variants.some(v =>
        v.sizeId === sizeId && v.stock > 0 && (!data.hasColors || colorId === null || v.colorId === colorId));
    const colorHasStock = (colorId, sizeId) => data.variants.some(v =>
        v.colorId === colorId && v.stock > 0 && (!data.hasSizes || sizeId === null || v.sizeId === sizeId));

    function showError(text) { errorEl.textContent = text; errorEl.classList.remove('d-none'); }
    function hideError() { errorEl.textContent = ''; errorEl.classList.add('d-none'); }

    function setOption(radio, available, availableAnywhere, otherName) {
        radio.disabled = !available;
        const label = document.querySelector('label[for="' + radio.id + '"]');
        if (label) {
            const base = radio.dataset.name;
            label.title = available ? base : base + ' – ' + (availableAnywhere ? 'not available with the selected ' + otherName : 'out of stock');
        }
    }

    function missingMessage(selSize, selColor) {
        const missing = [];
        if (data.hasSizes && selSize === null) missing.push('size');
        if (data.hasColors && selColor === null) missing.push('color');
        return missing.length ? 'Please select a ' + missing.join(' and ') + '.' : '';
    }

    function clampQty() {
        const max = parseInt(qtyRoot.dataset.max, 10);
        let q = parseInt(qtyInput.value, 10);
        if (!Number.isFinite(q) || q < 1) q = 1;
        if (Number.isFinite(max) && max >= 1 && q > max) q = max;
        qtyInput.value = q;
        return q;
    }

    function resetView() {
        contentEl.classList.add('d-none');
        loadingEl.classList.remove('d-none');
        hideError();
        sizeList.innerHTML = '';
        colorList.innerHTML = '';
        sizeGroup.classList.add('d-none');
        colorGroup.classList.add('d-none');
        sizeLabel.textContent = '';
        colorLabel.textContent = '';
        nameEl.textContent = '';
        priceEl.textContent = '';
        imageEl.classList.add('d-none');
        hintEl.textContent = '';
        stockEl.textContent = '';
        clearBtn.classList.add('d-none');
        qtyInput.value = 1;
        delete qtyRoot.dataset.max;
        qtyInput.removeAttribute('max');
        submitBtn.disabled = true;
    }

    // Enables or disables options and the Add button to match the current selection.
    function update(notice) {
        if (!data) return;

        // Old variants with no size or color link: nothing can be chosen.
        if (data.hasVariants && !data.hasSizes && !data.hasColors) {
            submitBtn.disabled = true;
            return;
        }

        const sRadio = data.hasSizes ? chosen(sizeRadios()) : null;
        const cRadio = data.hasColors ? chosen(colorRadios()) : null;
        const selSize = idOf(sRadio);
        const selColor = idOf(cRadio);

        sizeRadios().forEach(r => {
            const id = parseInt(r.value, 10);
            setOption(r, sizeHasStock(id, selColor), data.variants.some(v => v.sizeId === id && v.stock > 0), 'color');
        });
        colorRadios().forEach(r => {
            const id = parseInt(r.value, 10);
            setOption(r, colorHasStock(id, selSize), data.variants.some(v => v.colorId === id && v.stock > 0), 'size');
        });

        const complete = (!data.hasSizes || selSize !== null) && (!data.hasColors || selColor !== null);
        const variant = data.hasVariants && complete ? findVariant(selSize, selColor) : null;

        // A choice that is not buyable (stock changed): reset and say so.
        if (data.hasVariants && complete && (!variant || variant.stock <= 0)) {
            sizeRadios().concat(colorRadios()).forEach(r => { r.checked = false; });
            update('That combination is no longer available. Please choose again.');
            return;
        }

        sizeLabel.textContent = sRadio ? '— ' + sRadio.dataset.name : '';
        colorLabel.textContent = cRadio ? '— ' + cRadio.dataset.name : '';

        let stock = null;
        if (!data.hasVariants) stock = data.stock;
        else if (variant) stock = variant.stock;
        const canAdd = stock !== null && stock > 0;

        if (canAdd) {
            qtyRoot.dataset.max = stock;
            qtyInput.max = stock;
            clampQty();
            stockEl.className = 'small mb-3 text-success';
            stockEl.textContent = 'In stock (' + stock + ' available)';
            hintEl.textContent = '';
        } else {
            delete qtyRoot.dataset.max;
            qtyInput.removeAttribute('max');
            const anyStock = data.hasVariants ? data.variants.some(v => v.stock > 0) : data.stock > 0;
            if (!anyStock) {
                stockEl.className = 'small mb-3 text-danger';
                stockEl.textContent = 'Out of stock';
                hintEl.textContent = '';
            } else {
                stockEl.className = 'small mb-3 text-muted';
                stockEl.textContent = 'Select your options to see availability.';
                hintEl.textContent = notice || missingMessage(selSize, selColor);
            }
        }

        submitBtn.disabled = !canAdd || busy;
        clearBtn.classList.toggle('d-none', selSize === null && selColor === null);
    }

    function render() {
        nameEl.textContent = data.name;

        priceEl.textContent = '';
        if (data.originalPriceText) {
            const old = document.createElement('span');
            old.className = 'text-decoration-line-through text-muted small me-2';
            old.textContent = data.originalPriceText;
            const now = document.createElement('span');
            now.className = 'text-success fw-bold';
            now.textContent = data.priceText;
            const badge = document.createElement('span');
            badge.className = 'badge bg-success ms-2';
            badge.textContent = '-' + data.discountPercentage + '%';
            priceEl.append(old, now, badge);
        } else {
            const now = document.createElement('span');
            now.className = 'fw-bold';
            now.textContent = data.priceText;
            priceEl.append(now);
        }

        if (data.imageUrl) {
            imageEl.src = data.imageUrl;
            imageEl.classList.remove('d-none');
        }

        if (data.hasVariants && !data.hasSizes && !data.hasColors)
            showError("This product's options are being updated. Please check back soon.");

        sizeList.innerHTML = '';
        sizeGroup.classList.toggle('d-none', !data.hasSizes);
        data.sizes.forEach(s => {
            const wrap = document.createElement('div');
            wrap.className = 'variant-choice';
            const input = document.createElement('input');
            input.type = 'radio';
            input.className = 'variant-radio qa-size-radio';
            input.name = 'qaSizeChoice';
            input.id = 'qa-size-' + s.id;
            input.value = s.id;
            input.dataset.name = s.name;
            const label = document.createElement('label');
            label.className = 'size-box';
            label.htmlFor = input.id;
            label.title = s.name;
            label.textContent = s.name;
            wrap.append(input, label);
            sizeList.appendChild(wrap);
        });

        colorList.innerHTML = '';
        colorGroup.classList.toggle('d-none', !data.hasColors);
        data.colors.forEach(c => {
            const wrap = document.createElement('div');
            wrap.className = 'variant-choice';
            const input = document.createElement('input');
            input.type = 'radio';
            input.className = 'variant-radio qa-color-radio';
            input.name = 'qaColorChoice';
            input.id = 'qa-color-' + c.id;
            input.value = c.id;
            input.dataset.name = c.name;
            const label = document.createElement('label');
            label.className = 'color-choice';
            label.htmlFor = input.id;
            label.title = c.name;
            const swatch = document.createElement('span');
            swatch.className = 'color-swatch color-swatch-lg';
            if (c.hex && hexPattern.test(c.hex)) swatch.style.backgroundColor = c.hex;
            else swatch.classList.add('color-swatch-nohex');
            const nm = document.createElement('span');
            nm.className = 'color-name small';
            nm.textContent = c.name;
            label.append(swatch, nm);
            wrap.append(input, label);
            colorList.appendChild(wrap);
        });

        loadingEl.classList.add('d-none');
        contentEl.classList.remove('d-none');
        qtyInput.value = 1;
        update();
    }

    // Opens the popup for a product. fallbackUrl (its Details page) is used only if the options cannot be loaded.
    window.openQuickAddModal = async function (productId, fallbackUrl) {
        const seq = ++requestSeq;
        data = null;
        resetView();

        const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
        modal.show();

        try {
            const response = await fetch('/Cart/QuickAddOptions?productId=' + encodeURIComponent(productId), {
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (seq !== requestSeq) return;

            if (response.url.includes('/Account/Login')) {   // session expired
                window.location.href = response.url;
                return;
            }
            if (!response.ok) throw new Error('HTTP ' + response.status);

            const json = await response.json();
            if (seq !== requestSeq) return;

            if (!json.success) {
                modal.hide();
                showToast(json.message || 'This product is not available.', 'danger');
                return;
            }

            json.sizes = json.sizes || [];
            json.colors = json.colors || [];
            json.variants = (json.variants || []).map(v => ({ id: v.id, sizeId: v.sizeId ?? null, colorId: v.colorId ?? null, stock: v.stock }));
            data = json;
            render();
        } catch (err) {
            if (seq !== requestSeq) return;
            console.error('Quick add options failed to load:', err);
            modal.hide();
            if (fallbackUrl) window.location.href = fallbackUrl;
            else showToast('Could not load the product options.', 'danger');
        }
    };

    form.addEventListener('change', e => {
        if (e.target.matches('.qa-size-radio, .qa-color-radio')) {
            hideError();
            update();
        }
    });
    clearBtn.addEventListener('click', () => {
        sizeRadios().concat(colorRadios()).forEach(r => { r.checked = false; });
        update();
    });
    qtyInput.addEventListener('change', clampQty);

    // Closing the popup also cancels any answer still on its way.
    modalEl.addEventListener('hidden.bs.modal', () => {
        requestSeq++;
        data = null;
        resetView();
    });

    form.addEventListener('submit', async function (e) {
        e.preventDefault();
        if (busy || !data) return;
        hideError();

        let variantId = null;
        if (data.hasVariants) {
            const selSize = idOf(data.hasSizes ? chosen(sizeRadios()) : null);
            const selColor = idOf(data.hasColors ? chosen(colorRadios()) : null);

            const missing = missingMessage(selSize, selColor);
            if (missing) { hintEl.textContent = missing; return; }

            const variant = findVariant(selSize, selColor);
            if (!variant || variant.stock <= 0) { showError('That option is not available.'); return; }
            variantId = variant.id;
        }

        const quantity = clampQty();

        busy = true;
        submitBtn.disabled = true;
        try {
            const payload = { productId: String(data.productId), quantity: String(quantity) };
            if (variantId !== null) payload.variantId = String(variantId);

            const result = await postJson('/Cart/AddToCartAjax', payload);
            if (!result) return;   // sent to the login page

            if (result.success) {
                bootstrap.Modal.getInstance(modalEl)?.hide();
                showToast(result.message || 'Added to cart successfully!');
                applyCartCount(result.cartCount);
            } else {
                showError(result.message || 'Could not add to cart.');
            }
        } catch (err) {
            console.error('Add to cart failed:', err);
            showError('Something went wrong. Please try again.');
        } finally {
            busy = false;
            update();
        }
    });

    // ---------- Similar items popup ----------
    (function () {
        const modalEl = document.getElementById('similarModal');
        const body = document.getElementById('similarBody');
        if (!modalEl || !body || !window.bootstrap) return;

        let seq = 0;   // ignores answers that arrive after the popup was closed or reopened

        function setLoading() {
            body.innerHTML = '';
            body.appendChild(createBrandLoader());
        }
        // Resolves when the pictures that load immediately are ready (or after timeoutMs, so it can never hang).
        function waitForImages(root, timeoutMs) {
            const imgs = Array.from(root.querySelectorAll('img'))
                .filter(img => img.loading !== 'lazy' && !img.complete);
            if (imgs.length === 0) return Promise.resolve();

            return new Promise(resolve => {
                let left = imgs.length;
                const done = () => { if (--left <= 0) resolve(); };
                imgs.forEach(img => {
                    img.addEventListener('load', done, { once: true });
                    img.addEventListener('error', done, { once: true });
                });
                setTimeout(resolve, timeoutMs);
            });
        }
        function createBrandLoader() {
            const wrap = document.createElement('div');
            wrap.className = 'modal-loader';
            wrap.setAttribute('role', 'status');

            const tpl = document.getElementById('brandMiniMarkTemplate');
            if (tpl) {
                wrap.appendChild(tpl.content.cloneNode(true));
            } else {
                const spinner = document.createElement('div');   // fallback: this is the plain circle you are seeing
                spinner.className = 'spinner-border';
                wrap.appendChild(spinner);
            }

            const label = document.createElement('span');
            label.className = 'visually-hidden';
            label.textContent = 'Loading...';
            wrap.appendChild(label);

            const lines = ['Finding pieces you will love...', 'Curated for your wardrobe.', 'Style is a way to express yourself.'];
            const text = document.createElement('p');
            text.className = 'modal-loader-text';
            text.textContent = lines[Math.floor(Math.random() * lines.length)];
            wrap.insertBefore(text, label);

            return wrap;
        }
        function setError(productId) {
            body.innerHTML = '';
            const wrap = document.createElement('div');
            wrap.className = 'text-center py-4';
            const msg = document.createElement('p');
            msg.textContent = 'Could not load similar items.';
            const retry = document.createElement('button');
            retry.type = 'button';
            retry.className = 'btn btn-primary btn-sm';
            retry.textContent = 'Try again';
            retry.addEventListener('click', () => window.openSimilarModal(productId));
            wrap.append(msg, retry);
            body.appendChild(wrap);
        }

        window.openSimilarModal = async function (productId) {
            const mine = ++seq;
            setLoading();
            bootstrap.Modal.getOrCreateInstance(modalEl).show();

            try {
                const response = await fetch('/Products/Similar/' + encodeURIComponent(productId), {
                    headers: { 'X-Requested-With': 'XMLHttpRequest' }
                });
                if (mine !== seq) return;
                if (!response.ok) throw new Error('HTTP ' + response.status);

                const html = await response.text();
                if (mine !== seq) return;

                // Build the cards off-screen and wait for their pictures, so the branded loader stays up until they are ready.
                const holder = document.createElement('div');
                holder.innerHTML = html;   // server-rendered, same trusted partial the Shop uses
                await waitForImages(holder, 5000);
                if (mine !== seq) return;

                body.replaceChildren(...holder.childNodes);
                body.scrollTop = 0;

            } catch (err) {
                if (mine !== seq) return;
                console.error('Similar items failed:', err);
                setError(productId);
            }
        };

        modalEl.addEventListener('hidden.bs.modal', () => { seq++; body.innerHTML = ''; });

        // The card icon and the Details button share one handler.
        document.addEventListener('click', function (e) {
            const btn = e.target.closest('.similar-btn');
            if (!btn) return;
            e.preventDefault();
            window.openSimilarModal(btn.dataset.productId);
        });

        // Only one overlay at a time: the login and quick-add popups wait for this one to finish closing.
        function afterSimilarClosed(fn) {
            if (!modalEl.classList.contains('show')) { fn(); return; }
            modalEl.addEventListener('hidden.bs.modal', fn, { once: true });
            bootstrap.Modal.getInstance(modalEl)?.hide();
        }

        const originalLogin = window.showLoginModal;
        window.showLoginModal = function () {
            const args = arguments;
            afterSimilarClosed(() => originalLogin.apply(null, args));
        };

        const originalQuickAdd = window.openQuickAddModal;
        if (typeof originalQuickAdd === 'function') {
            window.openQuickAddModal = function () {
                const args = arguments;
                afterSimilarClosed(() => originalQuickAdd.apply(null, args));
            };
        }
    })();
})();