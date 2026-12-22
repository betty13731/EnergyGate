 <?php

class Zend_View_Helper_NameElv extends Zend_View_Helper_Abstract
{
    protected $_nameElv;

    public function nameElv($elv)
    {
            $names = array('ap'=>'A+','an'=>'A-','rp'=>'R+','rn'=>'R-','cosf'=>'cos(Fi)');
            $this->_nameElv = $names[$elv];

        return $this->_nameElv;
    }
}