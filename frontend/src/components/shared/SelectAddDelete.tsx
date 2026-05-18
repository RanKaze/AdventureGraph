import { useState, useCallback } from 'react';
import { PlusIcon, TrashIcon } from './Icons';
import ConfirmModal from '../project/ConfirmModal';
import Selector from './Selector';

interface SelectAddDeleteProps {
  options: string[];
  value: string;
  onChange: (value: string) => void;
  onAdd: () => void;
  onDelete?: () => void;
  placeholder?: string;
  addTitle?: string;
  deleteTitle?: string;
  disabled?: boolean;
  showDelete?: boolean;
  showNoneOption?: boolean;
  noneLabel?: string;
  itemType?: string;
  modalTitle?: string;
  modalConfirmText?: string;
  modalCancelText?: string;
  modalVariant?: 'danger' | 'default';
}

export default function SelectAddDelete({
  options,
  value,
  onChange,
  onAdd,
  onDelete,
  placeholder = 'No items',
  addTitle = 'Add',
  deleteTitle = 'Delete',
  disabled = false,
  showDelete = false,
  showNoneOption = false,
  noneLabel = '[None]',
  itemType = 'item',
  modalTitle = 'Delete',
  modalConfirmText = 'Delete',
  modalCancelText = 'Cancel',
  modalVariant = 'danger',
}: SelectAddDeleteProps) {
  const [showModal, setShowModal] = useState(false);

  const handleDeleteClick = useCallback((e: React.MouseEvent) => {
    e.stopPropagation();
    setShowModal(true);
  }, []);

  const handleConfirm = useCallback(() => {
    onDelete?.();
    setShowModal(false);
  }, [onDelete]);

  const handleClose = useCallback(() => {
    setShowModal(false);
  }, []);

  return (
    <>
      <div className="select-add">
        <Selector
          options={options}
          value={value}
          onChange={onChange}
          placeholder={placeholder}
          disabled={disabled}
          showNoneOption={showNoneOption}
          noneLabel={noneLabel}
        />
        <div className="select-add-actions">
          <button className="sidebar-btn" onClick={onAdd} title={addTitle}>
            <PlusIcon size={14} />
          </button>
          {showDelete && onDelete && value && (
            <button className="sidebar-btn project-delete-btn" onClick={handleDeleteClick} title={deleteTitle}>
              <TrashIcon size={14} />
            </button>
          )}
        </div>
      </div>

      <ConfirmModal
        open={showModal}
        onClose={handleClose}
        onConfirm={handleConfirm}
        title={modalTitle}
        itemName={value || 'Unnamed'}
        itemType={itemType}
        confirmText={modalConfirmText}
        cancelText={modalCancelText}
        variant={modalVariant}
      />
    </>
  );
}
