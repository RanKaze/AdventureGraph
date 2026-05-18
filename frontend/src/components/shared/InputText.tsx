import { useState, useRef, useEffect, forwardRef } from 'react';

type InputProps = React.InputHTMLAttributes<HTMLInputElement>;
type TextareaProps = React.TextareaHTMLAttributes<HTMLTextAreaElement>;

interface InputTextProps extends Omit<InputProps, 'value' | 'onChange'> {
  value: string;
  onChange: (value: string) => void;
}

interface InputTextareaProps extends Omit<TextareaProps, 'value' | 'onChange'> {
  value: string;
  onChange: (value: string) => void;
}

export const InputText = forwardRef<HTMLInputElement, InputTextProps>(function InputText({ value, onChange, ...props }, ref) {
  const [local, setLocal] = useState(value);
  const composingRef = useRef(false);

  useEffect(() => {
    if (!composingRef.current) {
      setLocal(value);
    }
  }, [value]);

  return (
    <input
      ref={ref}
      value={local}
      onChange={e => {
        const v = e.target.value;
        setLocal(v);
        if (!composingRef.current) {
          onChange(v);
        }
      }}
      onCompositionStart={() => { composingRef.current = true; }}
      onCompositionEnd={e => {
        composingRef.current = false;
        const v = (e.target as HTMLInputElement).value;
        setLocal(v);
        onChange(v);
      }}
      {...props}
    />
  );
});

export const InputTextarea = forwardRef<HTMLTextAreaElement, InputTextareaProps>(function InputTextarea({ value, onChange, ...props }, ref) {
  const [local, setLocal] = useState(value);
  const composingRef = useRef(false);

  useEffect(() => {
    if (!composingRef.current) {
      setLocal(value);
    }
  }, [value]);

  return (
    <textarea
      ref={ref}
      value={local}
      onChange={e => {
        const v = e.target.value;
        setLocal(v);
        if (!composingRef.current) {
          onChange(v);
        }
      }}
      onCompositionStart={() => { composingRef.current = true; }}
      onCompositionEnd={e => {
        composingRef.current = false;
        const v = (e.target as HTMLTextAreaElement).value;
        setLocal(v);
        onChange(v);
      }}
      {...props}
    />
  );
});
