const uploadBtn = document.getElementById('uploadBtn');
const csvFile = document.getElementById('csvFile');
const logTableBody = document.getElementById('logTableBody');
const searchInput = document.getElementById('searchInput');

let searchTimeout;
searchInput.addEventListener('input', (e) => {
    clearTimeout(searchTimeout);
    searchTimeout = setTimeout(() => {
        loadLogs(e.target.value);
    }, 300);
});

// Upload Logic
uploadBtn.addEventListener('click', async () => {
    if (!csvFile.files[0]) return alert("Sélectionnez un fichier.");

    updateStatus("Envoi en cours...", "blue");
    const formData = new FormData();
    formData.append('file', csvFile.files[0]);

    try {
        const response = await fetch('/api/upload-logs', { method: 'POST', body: formData });
        const res = await response.json();
        
        document.getElementById('statInserted').innerText = res.inserted || 0;
        document.getElementById('statSkipped').innerText = res.skipped_duplicates || 0;
        updateStatus("Terminé", "green");
        
        loadLogs();
    } catch (err) {
        updateStatus("Erreur d'import", "red");
    }
});

// Search & Load
async function loadLogs(query = "") {
    const url = query ? `/api/logs?search=${encodeURIComponent(query)}` : '/api/logs';
    const response = await fetch(url);
    const result = await response.json();
    const logs = result.data || [];

    logTableBody.innerHTML = logs.map(log => `
        <tr>
            <td style="color:var(--text-dim)">${new Date(log.migration_start_time).toLocaleString()}</td>
            <td style="font-weight:600">${log.title || 'Inconnu'}</td>
            <td>${log.item_type}</td>
            <td><span class="status-tag ${log.status.toLowerCase() === 'successful' ? 'success' : 'failed'}">${log.status}</span></td>
            <td>${log.migration_action}</td>
        </tr>
    `).join('');
}

function updateStatus(text, color) {
    const s = document.getElementById('statStatus');
    s.innerText = text;
    s.style.color = `var(--${color === 'green' ? 'success' : (color === 'red' ? 'error' : 'primary')})`;
}

searchInput.addEventListener('input', (e) => loadLogs(e.target.value));
window.onload = () => loadLogs();