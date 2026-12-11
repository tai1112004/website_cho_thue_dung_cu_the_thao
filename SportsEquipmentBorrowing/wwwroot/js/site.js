window.initSwipePagination = function (containerId) {
    const container = document.getElementById(containerId);
    if (!container) return;

    let startX = 0;
    let startY = 0;

    container.addEventListener('touchstart', (e) => {
        if (e.changedTouches.length !== 1) return;
        startX = e.changedTouches[0].clientX;
        startY = e.changedTouches[0].clientY;
    }, { passive: true });

    container.addEventListener('touchend', (e) => {
        if (e.changedTouches.length !== 1) return;
        const dx = e.changedTouches[0].clientX - startX;
        const dy = e.changedTouches[0].clientY - startY;

        if (Math.abs(dx) < 55 || Math.abs(dx) < Math.abs(dy) * 1.4) return;

        if (dx < 0 && container.dataset.nextUrl) {
            window.location.href = container.dataset.nextUrl;
        } else if (dx > 0 && container.dataset.prevUrl) {
            window.location.href = container.dataset.prevUrl;
        }
    }, { passive: true });
};

window.initRealtimeNotifications = function () {
    if (typeof signalR === 'undefined') return;

    const desktopPopover = document.getElementById('sgDesktopBellPopover');
    const mobileToast = document.getElementById('sgMobileToast');
    if (!desktopPopover && !mobileToast) return;

    let hideTimer = null;

    function updateBadges(unreadCount) {
        document.querySelectorAll('.sg-bell-btn').forEach((btn) => {
            let badge = btn.querySelector('.sg-bell-badge');
            if (unreadCount > 0) {
                if (!badge) {
                    badge = document.createElement('span');
                    badge.className = 'sg-bell-badge';
                    btn.appendChild(badge);
                }
                badge.textContent = unreadCount;
            } else if (badge) {
                badge.remove();
            }
        });
    }

    function hideNotifications() {
        if (desktopPopover) desktopPopover.classList.remove('show');
        if (mobileToast) {
            mobileToast.style.transform = '';
            mobileToast.classList.remove('show');
        }
    }

    function showNotification(payload) {
        updateBadges(payload.unreadCount);
        if (hideTimer) clearTimeout(hideTimer);

        const isDesktop = window.innerWidth >= 992;
        if (isDesktop && desktopPopover) {
            desktopPopover.querySelector('.sg-notif-title').textContent = payload.title;
            desktopPopover.querySelector('.sg-notif-msg').textContent = payload.message;
            desktopPopover.setAttribute('href', payload.url || '/Notifications');
            desktopPopover.classList.add('show');
        } else if (mobileToast) {
            mobileToast.querySelector('.sg-notif-title').textContent = payload.title;
            mobileToast.querySelector('.sg-notif-msg').textContent = payload.message;
            mobileToast.querySelector('.sg-notif-link').setAttribute('href', payload.url || '/Notifications');
            mobileToast.style.transform = '';
            mobileToast.classList.add('show');
        }

        hideTimer = setTimeout(hideNotifications, 5000);
    }

    if (mobileToast) {
        let startX = 0;
        let currentDx = 0;
        let dragging = false;

        mobileToast.addEventListener('touchstart', (e) => {
            if (e.touches.length !== 1) return;
            startX = e.touches[0].clientX;
            currentDx = 0;
            dragging = true;
            mobileToast.style.transition = 'none';
        }, { passive: true });

        mobileToast.addEventListener('touchmove', (e) => {
            if (!dragging || e.touches.length !== 1) return;
            const dx = e.touches[0].clientX - startX;
            if (dx > 0) {
                currentDx = dx;
                mobileToast.style.transform = `translateX(${dx}px)`;
            }
        }, { passive: true });

        mobileToast.addEventListener('touchend', () => {
            if (!dragging) return;
            dragging = false;
            mobileToast.style.transition = '';
            if (currentDx > 45) {
                if (hideTimer) clearTimeout(hideTimer);
                hideNotifications();
            } else {
                mobileToast.style.transform = '';
            }
        }, { passive: true });
    }

    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/notifications')
        .withAutomaticReconnect()
        .build();

    connection.on('ReceiveNotification', (payload) => {
        showNotification(payload);
    });

    connection.start().catch(() => {});
};

window.initAddToCartAnimation = function () {
    document.querySelectorAll('.sg-add-to-cart-form').forEach((form) => {
        form.addEventListener('submit', async (e) => {
            e.preventDefault();
            const submitBtn = form.querySelector('button[type="submit"]');
            if (!submitBtn || submitBtn.disabled) return;

            submitBtn.disabled = true;
            try {
                const response = await fetch('/BorrowCart/AddAjax', {
                    method: 'POST',
                    body: new FormData(form),
                    headers: { 'X-Requested-With': 'XMLHttpRequest' }
                });

                if (response.status === 401 || response.redirected) {
                    window.location.href = '/Account/Login?ReturnUrl=' + encodeURIComponent(window.location.pathname + window.location.search);
                    return;
                }

                const data = await response.json();
                if (!data.success) {
                    alert(data.message);
                    return;
                }

                const targetCartBtn = Array.from(document.querySelectorAll('.sg-cart-btn'))
                    .find((el) => el.offsetParent !== null);

                if (targetCartBtn) {
                    const cardEl = form.closest('.sg-card');
                    const sourceImg = cardEl ? cardEl.querySelector('img') : null;
                    const startEl = sourceImg || submitBtn;
                    const startRect = startEl.getBoundingClientRect();
                    const endRect = targetCartBtn.getBoundingClientRect();

                    const startX = startRect.left + startRect.width / 2 - 28;
                    const startY = startRect.top + startRect.height / 2 - 28;

                    const flyer = document.createElement('div');
                    flyer.className = 'sg-fly-item';
                    if (sourceImg && sourceImg.src) {
                        const imgClone = document.createElement('img');
                        imgClone.src = sourceImg.src;
                        flyer.appendChild(imgClone);
                    } else {
                        flyer.innerHTML = '<i class="bi bi-trophy-fill fs-5"></i>';
                    }
                    flyer.style.left = startX + 'px';
                    flyer.style.top = startY + 'px';
                    document.body.appendChild(flyer);

                    const dx = (endRect.left + endRect.width / 2 - 28) - startX;
                    const dy = (endRect.top + endRect.height / 2 - 28) - startY;

                    const anim = flyer.animate([
                        { transform: 'translate(0, 0) scale(1)', opacity: 1 },
                        { transform: `translate(${dx * 0.45}px, ${Math.min(dy * 0.45, -60)}px) scale(0.85)`, opacity: 0.95, offset: 0.45 },
                        { transform: `translate(${dx}px, ${dy}px) scale(0.28)`, opacity: 0.4 }
                    ], {
                        duration: 720,
                        easing: 'cubic-bezier(0.25, 0.8, 0.25, 1)',
                        fill: 'forwards'
                    });

                    anim.onfinish = () => {
                        flyer.remove();
                        document.querySelectorAll('.sg-cart-btn').forEach((btn) => {
                            let badge = btn.querySelector('.sg-cart-badge');
                            if (data.cartCount > 0) {
                                if (!badge) {
                                    badge = document.createElement('span');
                                    badge.className = 'sg-bell-badge sg-cart-badge';
                                    badge.style.backgroundColor = 'var(--sg-primary)';
                                    btn.appendChild(badge);
                                }
                                badge.textContent = data.cartCount;
                            }
                            btn.classList.remove('sg-cart-bounce');
                            void btn.offsetWidth;
                            btn.classList.add('sg-cart-bounce');
                        });
                    };
                }
            } catch {
                form.submit();
            } finally {
                submitBtn.disabled = false;
            }
        });
    });
};
