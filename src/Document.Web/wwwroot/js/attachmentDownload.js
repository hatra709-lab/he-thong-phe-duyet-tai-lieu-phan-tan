
export async function downloadFile(fileName, streamReference) {
    const arrayBuffer = await streamReference.arrayBuffer();

    const blob = new Blob([arrayBuffer], {
        type: "application/octet-stream"
    });

    const url = URL.createObjectURL(blob);

    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;

    document.body.appendChild(link);
    link.click();
    link.remove();

    setTimeout(() => URL.revokeObjectURL(url), 1000);
}
