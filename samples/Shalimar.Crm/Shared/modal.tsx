import { useLayoutEffect, useRef, type ReactNode, type RefObject } from 'react'
import { X } from 'lucide-react'
/** Close and restore focus before React removes the dialog from the DOM. */
export function useNativeDialog(
    ref: RefObject<HTMLDialogElement | null>,
    open = true,
) {
    useLayoutEffect(() => {
        if (!open || !ref.current) return
        const dialog = ref.current
        const opener = document.activeElement
        dialog.showModal()
        return () => {
            dialog.close()
            if (opener instanceof HTMLElement && opener.isConnected)
                opener.focus()
        }
    }, [open, ref])
}
export function Modal({
    title,
    children,
    close,
    wide = false,
}: {
    title: string
    children: ReactNode
    close: () => void
    wide?: boolean
}) {
    const dialog = useRef<HTMLDialogElement>(null)
    useNativeDialog(dialog)
    return (
        <dialog
            ref={dialog}
            className={`crm-dialog ${wide ? 'dialog-wide' : ''}`}
            aria-labelledby="dialog-title"
            onCancel={(event) => {
                event.preventDefault()
                close()
            }}
            onClick={(event) => {
                if (event.target === event.currentTarget) {
                    const box = event.currentTarget.getBoundingClientRect()
                    if (
                        event.clientX < box.left ||
                        event.clientX > box.right ||
                        event.clientY < box.top ||
                        event.clientY > box.bottom
                    )
                        close()
                }
            }}
        >
            <div className="dialog-header">
                <h2 id="dialog-title">{title}</h2>
                <button
                    type="button"
                    className="icon-button"
                    aria-label="Close dialog"
                    onClick={close}
                >
                    <X size={20} />
                </button>
            </div>
            {children}
        </dialog>
    )
}
