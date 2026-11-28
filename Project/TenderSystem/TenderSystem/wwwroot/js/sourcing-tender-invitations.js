document.querySelector('[data-sourcing-feedback]')?.showModal();

document.querySelectorAll('[data-tender-dialog]').forEach(button => {
    button.addEventListener('click', () => {
        document.getElementById(button.dataset.tenderDialog).showModal();
    });
});

document.querySelectorAll('[data-tender-dialog-close]').forEach(button => {
    button.addEventListener('click', () => button.closest('dialog').close());
});

const invitationForm = document.getElementById('tenderInvitationForm');
if (invitationForm) {
    const suppliers = [...invitationForm.querySelectorAll('input[name="supplierIds"]')];
    const picker = document.getElementById('tenderSupplierPicker');
    const selectAll = document.getElementById('tenderSelectAll');
    const countLabel = document.getElementById('tenderSupplierCount');
    const reviewButton = document.getElementById('tenderReviewButton');
    const reviewList = document.getElementById('tenderSelectedSuppliers');
    const dialog = document.getElementById('confirmTenderInvitations');
    const selected = () => suppliers.filter(supplier => supplier.checked);

    function updateSelection() {
        const count = selected().length;
        countLabel.textContent = count ? '(' + count + ' selected)' : '';
        selectAll.checked = count === suppliers.length;
        selectAll.indeterminate = count > 0 && !selectAll.checked;
        reviewButton.disabled = count === 0;
    }

    invitationForm.addEventListener('change', event => {
        if (event.target === selectAll) {
            suppliers.forEach(supplier => { supplier.checked = selectAll.checked; });
        }
        updateSelection();
    });

    reviewButton.addEventListener('click', () => {
        reviewList.replaceChildren(...selected().map(supplier => {
            const item = document.createElement('li');
            item.textContent = supplier.closest('label').textContent.trim();
            return item;
        }));
        bootstrap.Dropdown.getInstance(picker)?.hide();
        dialog.showModal();
    });

    invitationForm.addEventListener('submit', event => {
        if (!dialog.open || !selected().length) {
            event.preventDefault();
            return;
        }
        event.submitter.disabled = true;
        event.submitter.textContent = 'Sending…';
    });
    updateSelection();
}

const historyToggle = document.getElementById('invitationHistoryToggle');
historyToggle?.addEventListener('click', () => {
    const table = document.getElementById('invitationHistoryTable');
    table.hidden = !table.hidden;
    historyToggle.textContent = table.hidden ? 'Show table' : 'Hide table';
    historyToggle.setAttribute('aria-expanded', String(!table.hidden));
});
