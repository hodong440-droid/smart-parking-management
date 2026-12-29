// Keep the original controls and form bindings when rows stack on small screens.
for (const table of document.querySelectorAll('.table-responsive > table')) {
    if (table.tHead?.rows.length !== 1 || table.tFoot || table.tHead.querySelector('a,button,input,select,[colspan]')) continue;
    const labels = Array.from(table.tHead.rows[0].cells, cell => cell.textContent.trim());
    if (labels.length < 3) continue;
    function labelRows() {
        for (const body of table.tBodies) {
            for (const row of body.rows) {
                if (row.cells.length !== labels.length) continue;
                labels.forEach((label, index) => {
                    if (label) row.cells[index].dataset.column = label;
                });
            }
        }
    }
    labelRows();
    table.classList.add('compact-list');
    new MutationObserver(labelRows).observe(table, {childList:true, subtree:true});
}
