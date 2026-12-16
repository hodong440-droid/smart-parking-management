window.ParkingInputs = (() => {
    function plate(raw) {
        if (!raw.trim()) return 'Cần nhập biển số xe.';
        if (raw.length > 30) return 'Biển số quá dài.';
        const input = raw.trim().replaceAll(' ', '');
        if (/[^a-zA-Z0-9.-]/.test(input)) return 'Biển số có ký tự không hợp lệ.';
        const value = input.replace(/[.-]/g, '').toUpperCase();
        if (!/^[0-9]{2}[A-Z]/.test(value))
            return 'Biển phải bắt đầu bằng 2 chữ số và 1 chữ cái, ví dụ 37A.';
        if (/\D/.test(value.slice(3))) return 'Sau 1 chữ cái chỉ được nhập 5 chữ số.';
        if (value.length !== 8) return count(value.length, 8, ' chữ số cuối.');
        return /^\d{2}[A-Za-z]-?\d{3}\.?\d{2}$/.test(input) ? '' :
            'Dấu phân cách sai vị trí. Nhập 37A12345 hoặc 37A-123.45.';
    }
    function count(actual, expected, suffix=' chữ số.') {
        if (actual === expected) return '';
        return (actual < expected ? 'Thiếu ' : 'Thừa ') + Math.abs(expected - actual) + suffix;
    }
    function phone(raw) {
        const value = raw.trim().replace(/[ .-]/g,'').replace(/^\+84/, '0');
        if (!/^0[35789]\d*$/.test(value)) return 'Nhập số di động bắt đầu bằng 03, 05, 07, 08 hoặc 09. Có thể dùng +84 thay số 0.';
        return count(value.length, 10);
    }
    function otp(raw) {
        const value = raw.trim();
        return /^\d+$/.test(value) ? count(value.length, 6) : 'OTP phải gồm đúng 6 chữ số.';
    }
    function code(raw) {
        return /^(?:[a-f0-9]{32}|[a-f0-9]{8}-(?:[a-f0-9]{4}-){3}[a-f0-9]{12})$/i.test(raw.trim())
            ? '' : 'Mã cần đủ 32 ký tự từ 0–9 và A–F. Hãy dán mã hoặc quét lại QR.';
    }
    let sequence = 0;
    function bind(field, rule) {
        const note = document.createElement('small');
        note.id = 'validation-' + ++sequence;
        note.className = 'invalid-feedback';
        note.setAttribute('aria-live','polite');
        field.after(note);
        field.setAttribute('aria-describedby',note.id);
        function check() {
            const error = rule(field.value);
            field.setCustomValidity(error);
            field.classList.toggle('is-invalid', !!error);
            field.setAttribute('aria-invalid',String(!!error));
            note.textContent = error;
            return !error;
        }
        field.addEventListener('input',check);
        field.addEventListener('change',check);
        field.addEventListener('invalid',check);
        return check;
    }
    return {plate,phone,otp,code,bind};
})();
