import { SettingsIcon } from "./Icons";

interface SettingsButtonProps {
  onClick: () => void;
}

export default function SettingsButton({ onClick }: SettingsButtonProps) {
  return (
    <button className="settings-button" onClick={onClick} title="Settings">
      <SettingsIcon size={24} />
    </button>
  );
}
