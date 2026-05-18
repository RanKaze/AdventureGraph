import { useState, useRef, useEffect, useCallback } from 'react';
import { createPortal } from 'react-dom';
import { ChevronDownIcon, CheckIcon } from './Icons';
import { InputText } from './InputText';

export interface SelectorOption {
  value: string;
  label: string;
}

interface SelectorProps {
  options: string[] | SelectorOption[];
  value: string;
  onChange: (value: string) => void;
  placeholder?: string;
  disabled?: boolean;
  showNoneOption?: boolean;
  noneLabel?: string;
  label?: string;
}

export default function Selector({
  options,
  value,
  onChange,
  placeholder = 'No items',
  disabled = false,
  showNoneOption = false,
  noneLabel = '[None]',
  label,
}: SelectorProps) {
  const normalizedOptions: SelectorOption[] = options.map((o) =>
    typeof o === 'string' ? { value: o, label: o } : o
  );
  const [isOpen, setIsOpen] = useState(false);
  const [highlightedIndex, setHighlightedIndex] = useState(-1);
  const [inputValue, setInputValue] = useState('');
  const containerRef = useRef<HTMLDivElement>(null);
  const triggerRef = useRef<HTMLDivElement>(null);
  const dropdownRef = useRef<HTMLDivElement>(null);
  const listInnerRef = useRef<HTMLDivElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const [dropdownPos, setDropdownPos] = useState<{ top: number; left: number; width: number; maxHeight?: number } | null>(null);

  const isEmpty = normalizedOptions.length === 0 && !showNoneOption;
  const isDisabled = disabled || isEmpty;

  const noneOption: SelectorOption = { value: '', label: noneLabel };
  const placeholderOption: SelectorOption = { value: '', label: placeholder };

  const allOptions: SelectorOption[] = showNoneOption
    ? [noneOption, ...normalizedOptions]
    : isEmpty
      ? [placeholderOption]
      : normalizedOptions;

  const filteredOptions = inputValue.trim()
    ? allOptions.filter(o => o.label.toLowerCase().includes(inputValue.toLowerCase()))
    : allOptions;

  const displayLabel = isEmpty
    ? placeholder
    : value === '' && showNoneOption
      ? noneLabel
      : normalizedOptions.find(o => o.value === value)?.label ?? value ?? placeholder;

  const handleToggle = useCallback(() => {
    if (isDisabled) return;
    setIsOpen((prev) => !prev);
    if (!isOpen) {
      setInputValue('');
    }
  }, [isDisabled, isOpen]);

  const handleSelect = useCallback((option: SelectorOption) => {
    if (isEmpty) return;
    onChange(option.value);
    setIsOpen(false);
    setInputValue('');
  }, [isEmpty, onChange]);

  const handleInputChange = useCallback((val: string) => {
    setInputValue(val);
    if (!isOpen) {
      setIsOpen(true);
    }
    setHighlightedIndex(0);
  }, [isOpen]);

  const handleInputKeyDown = useCallback((e: React.KeyboardEvent<HTMLInputElement>) => {
    if (isDisabled) return;

    switch (e.key) {
      case 'Enter':
        e.preventDefault();
        if ((e.nativeEvent as KeyboardEvent).isComposing) return;
        if (isOpen && highlightedIndex >= 0 && filteredOptions[highlightedIndex]) {
          handleSelect(filteredOptions[highlightedIndex]);
        } else if (filteredOptions.length === 1) {
          handleSelect(filteredOptions[0]);
        }
        break;
      case 'Escape':
        setIsOpen(false);
        setInputValue('');
        break;
      case 'ArrowDown':
        e.preventDefault();
        if (!isOpen) {
          setIsOpen(true);
          setHighlightedIndex(0);
        } else {
          setHighlightedIndex((prev) =>
            prev < filteredOptions.length - 1 ? prev + 1 : prev
          );
        }
        break;
      case 'ArrowUp':
        e.preventDefault();
        if (!isOpen) {
          setIsOpen(true);
          setHighlightedIndex(filteredOptions.length - 1);
        } else {
          setHighlightedIndex((prev) => (prev > 0 ? prev - 1 : prev));
        }
        break;
      case 'Tab':
        setIsOpen(false);
        setInputValue('');
        break;
    }
  }, [isDisabled, isOpen, highlightedIndex, filteredOptions, handleSelect]);

  useEffect(() => {
    const handleClickOutside = (e: MouseEvent) => {
      const target = e.target as Node;
      if (
        containerRef.current &&
        !containerRef.current.contains(target) &&
        dropdownRef.current &&
        !dropdownRef.current.contains(target)
      ) {
        setIsOpen(false);
        setInputValue('');
      }
    };

    if (isOpen) {
      document.addEventListener('mousedown', handleClickOutside);
    }

    return () => {
      document.removeEventListener('mousedown', handleClickOutside);
    };
  }, [isOpen]);

  useEffect(() => {
    if (isOpen && listInnerRef.current && highlightedIndex >= 0) {
      const highlightedEl = listInnerRef.current.children[highlightedIndex] as HTMLElement;
      if (highlightedEl) {
        highlightedEl.scrollIntoView({ block: 'nearest' });
      }
    }
  }, [isOpen, highlightedIndex]);

  useEffect(() => {
    if (!isOpen) {
      setHighlightedIndex(-1);
      setInputValue('');
    }
  }, [isOpen]);

  useEffect(() => {
    if (isOpen && inputRef.current) {
      inputRef.current.focus();
    }
  }, [isOpen]);

  useEffect(() => {
    if (!isOpen) {
      setDropdownPos(null);
      return;
    }
    const GAP = 6;
    const MAX_HEIGHT = 280;
    const updatePos = () => {
      const rect = triggerRef.current?.getBoundingClientRect();
      if (!rect) return;

      const vw = window.innerWidth;
      const vh = window.innerHeight;

      // Horizontal: keep inside viewport
      let left = rect.left;
      let width = rect.width;
      if (left + width > vw - GAP) {
        left = vw - width - GAP;
      }
      if (left < GAP) {
        left = GAP;
      }

      // Vertical: prefer below, flip to above if needed
      const spaceBelow = vh - rect.bottom - GAP;
      const spaceAbove = rect.top - GAP;

      let top: number;
      let maxHeight: number | undefined;

      if (spaceBelow >= MAX_HEIGHT) {
        // Enough space below
        top = rect.bottom + GAP;
      } else if (spaceAbove >= MAX_HEIGHT) {
        // Not enough below, enough above → flip upward
        top = rect.top - MAX_HEIGHT - GAP;
        maxHeight = MAX_HEIGHT;
      } else if (spaceBelow >= spaceAbove) {
        // Neither side is enough, but below is larger
        top = rect.bottom + GAP;
        maxHeight = Math.max(spaceBelow, 80);
      } else {
        // Neither side is enough, above is larger
        top = GAP;
        maxHeight = Math.max(spaceAbove, 80);
      }

      setDropdownPos({ top, left, width, maxHeight });
    };
    updatePos();
    window.addEventListener('scroll', updatePos, true);
    window.addEventListener('resize', updatePos);
    return () => {
      window.removeEventListener('scroll', updatePos, true);
      window.removeEventListener('resize', updatePos);
    };
  }, [isOpen]);

  return (
    <div className="selector-wrapper" ref={containerRef}>
      {label && <span className="selector-label">{label}</span>}
      <div
        ref={triggerRef}
        className={`selector-trigger ${isOpen ? 'open' : ''} ${isDisabled ? 'disabled' : ''}`}
        onClick={handleToggle}
        tabIndex={isDisabled ? -1 : 0}
        role="combobox"
        aria-expanded={isOpen}
        aria-haspopup="listbox"
        aria-disabled={isDisabled}
      >
        {isOpen ? (
          <InputText
            ref={inputRef}
            className="selector-input"
            type="text"
            value={inputValue}
            onChange={handleInputChange}
            onKeyDown={handleInputKeyDown}
            placeholder={displayLabel}
            onClick={(e) => e.stopPropagation()}
          />
        ) : (
          <span className={`selector-value ${!value && showNoneOption ? 'placeholder' : ''}`}>
            {displayLabel}
          </span>
        )}
        <div className={`selector-arrow ${isOpen ? 'open' : ''}`}>
          <ChevronDownIcon size={16} />
        </div>
      </div>

      {isOpen && dropdownPos && createPortal(
        <div
          className="selector-dropdown"
          ref={dropdownRef}
          role="listbox"
          style={{
            position: 'fixed',
            top: dropdownPos.top,
            left: dropdownPos.left,
            width: dropdownPos.width,
            zIndex: 9999,
          }}
          aria-activedescendant={highlightedIndex >= 0 ? `option-${highlightedIndex}` : undefined}
        >
          <div
            className="selector-dropdown-inner"
            ref={listInnerRef}
            style={dropdownPos?.maxHeight ? { maxHeight: dropdownPos.maxHeight } : undefined}
          >
            {filteredOptions.length === 0 && (
              <div className="selector-option selector-option-empty">No matches</div>
            )}
            {filteredOptions.map((option, index) => {
              const isSelected = option.value === value;
              const isHighlighted = index === highlightedIndex;

              return (
                <div
                  key={option.value}
                  id={`option-${index}`}
                  className={`selector-option ${isSelected ? 'selected' : ''} ${isHighlighted ? 'highlighted' : ''}`}
                  onClick={() => handleSelect(option)}
                  onMouseEnter={() => setHighlightedIndex(index)}
                  role="option"
                  aria-selected={isSelected}
                >
                  <span className="selector-option-text">{option.label}</span>
                  {isSelected && (
                    <span className="selector-option-check">
                      <CheckIcon size={14} />
                    </span>
                  )}
                </div>
              );
            })}
          </div>
        </div>,
        document.body
      )}
    </div>
  );
}
