document.addEventListener('DOMContentLoaded', function () {
    const dropdownToggle = document.querySelector('.dropdown-sort-toggle');
    const dropdownMenu = document.querySelector('.dropdown-sort-menu');
    const dropdownLabel = document.querySelector('.dropdown-sort-label');
    const arrow = dropdownToggle?.querySelector('.arrow');
    const dropdownItems = document.querySelectorAll('.dropdown-sort-item');

    if (!dropdownToggle || !dropdownMenu) return;

    // Preseleziona "Rilevanza" di default
    const defaultItem = document.querySelector('.dropdown-sort-item[data-value="relevance"]');
    if (defaultItem) {
        defaultItem.classList.add('active', 'fw-semibold');
    }

    function setOpen(open) {
        dropdownMenu.style.opacity = open ? '1' : '0';
        dropdownMenu.style.visibility = open ? 'visible' : 'hidden';
        dropdownToggle.setAttribute('aria-expanded', open ? 'true' : 'false');
        if (arrow) {
            arrow.classList.toggle('active', open);
        }
    }

    // Toggle dropdown
    dropdownToggle.addEventListener('click', function (e) {
        e.preventDefault();
        e.stopPropagation();
        setOpen(dropdownToggle.getAttribute('aria-expanded') !== 'true');
    });

    // Selezione item: aggiorna la UI e notifica l'ordinamento scelto (lo ascolta la pagina risultati)
    dropdownItems.forEach(function (item) {
        item.addEventListener('click', function (e) {
            e.preventDefault();

            dropdownItems.forEach(i => i.classList.remove('active', 'fw-semibold'));
            this.classList.add('active', 'fw-semibold');

            const label = this.getAttribute('data-label');
            if (dropdownLabel && label) {
                dropdownLabel.textContent = label;
            }

            setOpen(false);

            document.dispatchEvent(new CustomEvent('risultati:ordina', {
                detail: { value: this.getAttribute('data-value') }
            }));
        });
    });

    // Chiudi dropdown quando si clicca fuori
    document.addEventListener('click', function (e) {
        if (!dropdownToggle.contains(e.target)) {
            setOpen(false);
        }
    });
});
