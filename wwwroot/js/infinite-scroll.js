// Generic infinite-scroll engine. Works for any list on the site.
// A container needs: data-infinite-scroll, data-url, data-page="1", data-has-more="true|false"
// data-skeleton-count (optional, default 3)
// Children: [data-role="items"], [data-role="sentinel"], [data-role="loading"] (optional fallback text), [data-role="end"]
// Optional: a <template data-role="skeleton"> inside the container defining what a placeholder card looks like.

(function () {
    function initContainer(container) {
        let isLoading = false;
        let page = parseInt(container.dataset.page || '1', 10);
        let hasMore = container.dataset.hasMore === 'true';
        const baseUrl = container.dataset.url;
        const skeletonCount = parseInt(container.dataset.skeletonCount || '3', 10);

        const skeletonCountMobile = parseInt(container.dataset.skeletonCountMobile || container.dataset.skeletonCount || '3', 10);
        const isMobile = () => window.matchMedia('(max-width: 767.98px)').matches;

        const itemsEl = container.querySelector('[data-role="items"]');
        const loadingEl = container.querySelector('[data-role="loading"]');
        const endEl = container.querySelector('[data-role="end"]');
        const sentinel = container.querySelector('[data-role="sentinel"]');
        const skeletonTemplate = container.querySelector('template[data-role="skeleton"]');

        let skeletonNodes = [];

        function showSkeletons() {
            if (!skeletonTemplate || !itemsEl) return;
            for (let i = 0; i < (isMobile() ? skeletonCountMobile : skeletonCount); i++) {
                const clone = skeletonTemplate.content.cloneNode(true);
                const wrapper = clone.firstElementChild;
                itemsEl.appendChild(wrapper);
                skeletonNodes.push(wrapper);
            }
        }

        function removeSkeletons() {
            skeletonNodes.forEach((node) => node.remove());
            skeletonNodes = [];
        }

        if (!hasMore) {
            if (endEl) endEl.style.display = 'block';
            return; // small dataset — behaves like a normal list, no observer needed
        }

        async function loadNextPage() {
            if (isLoading || !hasMore) return;
            isLoading = true;

            showSkeletons();
            if (loadingEl) loadingEl.style.display = 'block';

            const nextPage = page + 1;
            const url = new URL(baseUrl, window.location.origin);
            url.searchParams.set('page', nextPage);

            try {
                const response = await fetch(url.toString(), {
                    headers: { 'X-Requested-With': 'XMLHttpRequest' }
                });

                if (!response.ok) throw new Error('Failed to load more items');

                const html = await response.text();

                const hasMoreHeader = response.headers.get('X-Has-More');

                if (hasMoreHeader === null) {
                    throw new Error('X-Has-More header missing from server response');
                }

                const serverHasMore = response.headers.get('X-Has-More') === 'true';

                removeSkeletons();

                if (itemsEl && html.trim().length > 0) {
                    itemsEl.insertAdjacentHTML('beforeend', html);
                }

                page = nextPage;
                hasMore = serverHasMore;

                if (!hasMore) {
                    if (loadingEl) loadingEl.style.display = 'none';
                    if (endEl) endEl.style.display = 'block';
                    observer.unobserve(sentinel);
                }
            } catch (err) {
                console.error('Infinite scroll load failed:', err);
                removeSkeletons();
                if (loadingEl) loadingEl.style.display = 'none';
            } finally {
                isLoading = false;
                if (hasMore && loadingEl) loadingEl.style.display = 'none';
            }
        }

        const observer = new IntersectionObserver((entries) => {
            entries.forEach((entry) => {
                if (entry.isIntersecting) {
                    loadNextPage();
                }
            });
        }, { rootMargin: '1200px 0px' });

        if (sentinel) observer.observe(sentinel);
    }

    document.addEventListener('DOMContentLoaded', function () {
        document.querySelectorAll('[data-infinite-scroll]').forEach(initContainer);
    });
})();