namespace PrinterApp.WindowsShell.DevicePages;

/// <summary>What is changed in the pages of a printer before their own scripts run.</summary>
internal static class DevicePageScript
{
    /// <remarks>
    /// Direct connections do not go through the requests that are checked: they are taken away.
    /// The windows that open files and folders too; a file chosen in a form, for an update of the printer, stays possible.
    /// A form sent to a new window stays in this one: sent again from outside, it would lose what was typed.
    /// Printing the page would open the print window of the system, over the application.
    /// </remarks>
    public const string Source = """
        (() => {
          for (const name of ['RTCPeerConnection', 'webkitRTCPeerConnection', 'WebTransport', 'showOpenFilePicker', 'showSaveFilePicker', 'showDirectoryPicker']) delete window[name];
          window.print = () => {};

          const isFrame = (place, name) => {
            try {
              if (place.name === name) return true;
              for (let i = 0; i < place.length; i++) if (isFrame(place[i], name)) return true;
            } catch { /* A page that cannot be looked into. */ }
            return false;
          };
          const opensWindow = target => {
            const name = target.toLowerCase();
            if (name === '' || name === '_self' || name === '_parent' || name === '_top') return false;
            return name === '_blank' || !isFrame(window.top, target);
          };
          const stay = (form, button) => {
            const ofButton = button?.getAttribute('formtarget');
            if (ofButton) {
              if (opensWindow(ofButton)) button.setAttribute('formtarget', '_top');
              return;
            }
            const ofForm = form.getAttribute('target') ?? document.querySelector('base[target]')?.getAttribute('target') ?? '';
            if (opensWindow(ofForm)) form.setAttribute('target', '_top');
          };

          window.addEventListener('submit', e => { if (e.target instanceof HTMLFormElement) stay(e.target, e.submitter); }, true);
          const submit = HTMLFormElement.prototype.submit;
          HTMLFormElement.prototype.submit = function () {
            stay(this, null);
            return submit.call(this);
          };
        })();
        """;
}
